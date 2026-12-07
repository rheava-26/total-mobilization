using System;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.ModLoader;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// SINGLE-PLAYER AGENT MODE: the decisions that differ from the dedicated server, kept in one place so the server's lab can run them.
	/// <para/>In a single-player world (a client process, Main.netMode == SinglePlayer) there is no network and no net thread: the client's own loop updates the world, the human in Main.myPlayer is the commander,
	/// the vanilla pause exists, and levies are drawn from their true positions. So here: no self-step, no stand-in commander, no <c>NetThreadGuard</c> need; the agent upkeep runs from the client's world update
	/// (<see cref="AgentSpSystem.PostUpdateEverything"/>) on the main thread and only on a tick the world really ran; tool calls reach the main thread through <see cref="MainThread"/> from the frame pass.
	/// <para/><see cref="Active"/> is true only for a loaded single-player world with agent mode on. <see cref="AsIf"/> is the lab's switch: the same code runs on a dedicated server tick (lab command lab_sp_*).
	/// </summary>
	public static class AgentSp
	{
		/// <summary>A single-player world is loaded and agent mode runs in it (set by AgentWorldDriver.OnWorldLoad, cleared on unload).</summary>
		public static volatile bool Active;
		/// <summary>Lab only: pretend to be single player for the decision code (dedicated server process).</summary>
		public static bool AsIf; public static int AsIfHumanSlot = -1;
		/// <summary>The game is paused by the player (vanilla pause, a menu, a window that lost focus) as seen from the last frame pass.</summary>
		public static volatile bool PlayerPaused;
		public static long UpkeepRuns, SkippedPaused, SkippedNoTick, SkippedFrozen, FramePasses, DisplayCalls, ShownByUs, HumanLinesFallback, IsolatedFrames, SlotFaults;
		public static bool Announce;
		/// <summary>Longest an acting call waits for the player's pause to end (ms); the lab shortens it.</summary>
		public static int WaitMaxMs = 12000;

		/// <summary>This process hosts the world itself: a dedicated server, or single player.</summary>
		public static bool Hosts => Main.dedServ || Active;
		/// <summary>Real single player (the lab's "as if" excluded): the client's own world, camera and chat exist.</summary>
		public static bool IsRealSp => Active && !AsIf;
		/// <summary>The condition under which agent mode may start in this process on a world load.</summary>
		public static bool WorldIsSp() => Main.netMode == NetmodeID.SinglePlayer && !Main.dedServ;

		/// <summary>The human's player slot (the commander): the real local player, also while an owner frame has swapped Main.myPlayer.</summary>
		public static int HumanSlot()
		{
			if (AsIf && AsIfHumanSlot >= 0) return AsIfHumanSlot;
			return global::Levy.Common.Owner.SoldierOwner.Depth > 0 ? 0 : Main.myPlayer;
		}

		public static Player Human() { int s = HumanSlot(); return s >= 0 && s < Main.maxPlayers ? Main.player[s] : null; }

		/// <summary>What a world tick may do for agents: run its upkeep, or why not.</summary>
		public enum Verdict { Run, PlayerPaused, NoWorldTick, FrozenByAgent }

		/// <summary>Pure decision (no game state): is this call a world tick that agent upkeep may follow? <paramref name="gamePaused"/>: vanilla pause or a menu; <paramref name="worldRan"/>: the world update really ran
		/// (the HoldInWorld detour saw DoUpdateInWorld go through); <paramref name="frozen"/>: an agent's freeze-frame holds the world and no step is owed.</summary>
		public static Verdict Decide(bool gamePaused, bool worldRan, bool frozen)
		{
			if (gamePaused) return Verdict.PlayerPaused;
			if (!worldRan) return frozen ? Verdict.FrozenByAgent : Verdict.NoWorldTick;
			return Verdict.Run;
		}

		/// <summary>Once per world update (PostUpdateEverything). Returns true when the upkeep ran. Lab: <paramref name="simPaused"/> and <paramref name="simWorldRan"/> stand in for the game's flags.</summary>
		public static bool OnWorldUpdate(bool? simPaused = null, bool? simWorldRan = null)
		{
			if (!Active || !AgentMode.On) return false;
			bool paused = simPaused ?? (Main.gamePaused || Main.gameMenu);
			bool ran = simWorldRan ?? AgentWorldDriver.TakeWorldRan();
			var v = Decide(paused, ran, AgentWorldDriver.Paused);
			switch (v)
			{
				case Verdict.PlayerPaused: SkippedPaused++; return false;
				case Verdict.FrozenByAgent: SkippedFrozen++; return false;
				case Verdict.NoWorldTick: SkippedNoTick++; return false;
			}
			UpkeepRuns++;
			AgentWorldDriver.SpUpkeep();
			return true;
		}

		/// <summary>The commander of a new agent levy: the human in single player, else the stand-in's name.</summary>
		public static (string Name, int Slot) Commander()
		{
			if (Active)
			{
				var h = Human(); int s = HumanSlot();
				if (h != null && h.active && !string.IsNullOrEmpty(h.name)) return (h.name, s);
			}
			return (AgentWorldDriver.CommanderName, 0);
		}

		/// <summary>Called by AgentWorldDriver's frame pass: tracks whether the game is paused by the player (the flag, or a world that has stopped counting ticks while frames still pass).</summary>
		private static uint _seenCount; private static long _changedMs = Environment.TickCount64;
		public static void FrameSeen()
		{
			FramePasses++;
			long now = Environment.TickCount64; uint c = Main.GameUpdateCount;
			if (c != _seenCount) { _seenCount = c; _changedMs = now; }
			PlayerPaused = Main.gamePaused || Main.gameMenu || (!AgentWorldDriver.Paused && now - _changedMs > 600);
		}

		/// <summary>Lab: what the frame pass would conclude for these flags.</summary>
		public static bool PausedFor(bool gamePaused, bool menu, long msSinceTick, bool frozen) => gamePaused || menu || (!frozen && msSinceTick > 600);

		/// <summary>The status line an agent reads while the human has the game paused.</summary>
		public const string PausedText = "WORLD PAUSED: the game is paused by the player. Nothing in the world moves until they unpause; a call that acts waits for it.";

		/// <summary>An acting call waits (up to <paramref name="maxMs"/>) while the human has the game paused; false when it is still paused after that.</summary>
		public static async Task<bool> WaitWhilePlayerPaused(bool acts, int maxMs = 12000)
		{
			if (!acts || !Active) return true;
			maxMs = Math.Min(maxMs, WaitMaxMs);
			int waited = 0;
			while (PlayerPaused && waited < maxMs) { await Task.Delay(100); waited += 100; }
			return !PlayerPaused;
		}

		// ---------------------------------------------------------------- chat
		/// <summary>The line is in the chat once: ChatHelper.BroadcastChatMessage displays it in some game versions' single-player path and not in others, so the display calls are counted and the line is shown here only when none happened.</summary>
		public static void Broadcast(Terraria.Localization.NetworkText text, Color color)
		{
			long before = DisplayCalls;
			ChatHelper.BroadcastChatMessage(text, color);
			if (IsRealSp && DisplayCalls == before) { try { Main.NewText(text.ToString(), color.R, color.G, color.B); ShownByUs++; } catch (Exception) { } }
		}

		private static bool _hooked;
		internal static void HookChat()
		{
			if (_hooked) return; _hooked = true;
			On_ChatHelper.DisplayMessage += CountDisplay;
			Terraria.Chat.On_ChatCommandProcessor.ProcessIncomingMessage += Processed;
		}
		internal static void UnhookChat()
		{
			if (!_hooked) return; _hooked = false;
			On_ChatHelper.DisplayMessage -= CountDisplay;
			Terraria.Chat.On_ChatCommandProcessor.ProcessIncomingMessage -= Processed;
		}
		private static void CountDisplay(On_ChatHelper.orig_DisplayMessage orig, Terraria.Localization.NetworkText text, Color color, byte author) { DisplayCalls++; orig(text, color, author); }

		[ThreadStatic] private static int _procDepth; [ThreadStatic] private static bool _procSaw;
		/// <summary>Single player: the human's typed line goes through ChatCommandProcessor.ProcessIncomingMessage. The usual path ends in BroadcastChatMessageAs (the chat spy hears it); when it does not, the line is passed to the agents here.</summary>
		private static void Processed(Terraria.Chat.On_ChatCommandProcessor.orig_ProcessIncomingMessage orig, Terraria.Chat.ChatCommandProcessor self, ChatMessage message, int clientId)
		{
			if (!Active || !AgentMode.On) { orig(self, message, clientId); return; }
			_procDepth++; _procSaw = false;
			try { orig(self, message, clientId); }
			finally { _procDepth--; }
			try
			{
				string t = (message?.Text ?? "").Trim();
				if (ShouldFallback(_procSaw, t, clientId, HumanSlot()) && clientId < Main.maxPlayers && Main.player[clientId].active)
				{ HumanLinesFallback++; AgentWorldDriver.Heard(Main.player[clientId].name, t, ChatSource.Human); }
			}
			catch (Exception) { }
		}
		/// <summary>Pure: should the typed line be passed to the agents by the fallback? Only when the chat spy did not hear it, it is not a command, and it came from the human's own slot.</summary>
		public static bool ShouldFallback(bool spyHeard, string text, int clientId, int humanSlot) => !spyHeard && !string.IsNullOrEmpty(text) && !text.StartsWith("/") && clientId >= 0 && clientId == humanSlot;
		/// <summary>The chat spy saw a line from a player while a typed line was being processed: the fallback stands aside.</summary>
		internal static void SpyHeardHuman() { if (_procDepth > 0) _procSaw = true; }

		// ---------------------------------------------------------------- the human's own input must never reach an agent body's item use
		/// <summary>An agent's item use runs inside an owner frame where Main.myPlayer is the body's slot, so vanilla code that reads the mouse for "the local player" would read the human's real buttons.
		/// For the length of an agent frame (single player) the mouse buttons and the cursor item read as untouched, and everything is put back after. Returns the saved state (call <see cref="EndIsolate"/> in a finally).</summary>
		public struct Saved { public bool On, L, R, LR, RR; public Item Cursor; public int HumanSlot; public Player HumanRef; }
		public static Saved BeginIsolate()
		{
			var s = new Saved();
			if (!Active) return s;
			s.On = true; s.L = Main.mouseLeft; s.R = Main.mouseRight; s.LR = Main.mouseLeftRelease; s.RR = Main.mouseRightRelease; s.Cursor = Main.mouseItem;
			s.HumanSlot = 0; s.HumanRef = Main.player[0];
			Main.mouseLeft = false; Main.mouseRight = false; Main.mouseLeftRelease = true; Main.mouseRightRelease = true;
			IsolatedFrames++;
			return s;
		}
		public static void EndIsolate(Saved s)
		{
			if (!s.On) return;
			Main.mouseLeft = s.L; Main.mouseRight = s.R; Main.mouseLeftRelease = s.LR; Main.mouseRightRelease = s.RR;
			if (!ReferenceEquals(Main.mouseItem, s.Cursor)) Main.mouseItem = s.Cursor;
			if (!ReferenceEquals(Main.player[s.HumanSlot], s.HumanRef)) { SlotFaults++; Main.player[s.HumanSlot] = s.HumanRef; }
		}
	}

	/// <summary>The single-player hooks of the client's own loop: the world-tick upkeep, the frame pass and the key that ends a freeze-frame.</summary>
	public sealed class AgentSpSystem : ModSystem
	{
		public static ModKeybind ResumeKey;

		public override void Load()
		{
			if (Main.dedServ) return;
			ResumeKey = KeybindLoader.RegisterKeybind(Mod, "ResumeAgentFreeze", Keys.Pause);
		}
		public override void Unload() { ResumeKey = null; AgentSp.UnhookChat(); }

		/// <summary>Last hook of a client update. The agent upkeep follows a tick the world really ran (AgentSp.Decide); never while the game is paused.</summary>
		public override void PostUpdateEverything() { if (AgentSp.Active && !AgentSp.AsIf) AgentSp.OnWorldUpdate(); }

		/// <summary>Every frame (also while the game is paused): the main-thread job queue, chat, the pause flag and the resume key.</summary>
		public override void PostUpdateInput()
		{
			if (!AgentSp.Active || AgentSp.AsIf) return;
			try { if (ResumeKey != null && ResumeKey.JustPressed && AgentWorldDriver.Paused) AgentWorldDriver.Resume("the player pressed the resume key"); } catch (Exception) { }
			AgentWorldDriver.SpFrame();
		}
	}
}
