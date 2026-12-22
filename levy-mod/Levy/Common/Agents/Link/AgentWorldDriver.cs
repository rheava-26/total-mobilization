using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Levy.Common.Agents.Perception;
using Levy.Common.Agents.Scripts;
using Levy.Common.Testing;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Agent mode's clock on the headless dedicated server. Inert unless <see cref="AgentMode.On"/>.
	/// <para/>Every pass of the server loop (Main.OnTickForThirdPartySoftwareOnly) it answers the HTTP threads' queued work, then:
	///  * with no client connected and <see cref="AgentMode.SelfStep"/>, steps the world one tick itself (the same in-process Main.Update the world checks use, <see cref="WorldStep"/>),
	///    with a stand-in commander in slot 0 (the levies' owner); a vanilla dedicated server does not update an empty world on its own;
	///  * with a client connected the server ticks on its own, and pausing skips Main.DoUpdateInWorld instead.
	/// While <see cref="Paused"/> nothing in the world moves (time, NPCs, projectiles, scripts), but tool calls are still answered, so an agent can look and think on a frozen frame.
	/// <see cref="StepTicks"/> advances a paused world by N ticks (single-stepping).
	/// After each world tick it runs agent upkeep: event detection, the shared perception scan every <see cref="AgentMode.ScanEvery"/> ticks, script steps and the run recorder.
	/// </summary>
	public sealed class AgentWorldDriver : ModSystem
	{
		public static bool Paused { get; private set; }
		/// <summary>A world is loaded and the link may answer.</summary>
		public static volatile bool WorldUp;
		public static string PauseReason = "";
		private static DateTime _pauseAt; private static bool _pauseTimed;
		private static int _stepBudget;
		private static bool _hooked, _stepping, _standIn;
		private static uint _lastCount;
		public static long NaturalTicks, SelfTicks, PausedPasses, LoopPasses;
		public const string CommanderName = "AgentCommander";
		public static Vector2 CommanderAt;
		private static int _savedMy;
		/// <summary>Upkeep cost (ms) of the last world tick, and the rolling mean of the perception scan.</summary>
		public static double LastUpkeepMs, UpkeepMsMean, ScanMsMean, ScanMsMax, ScanMsMaxGc, ScanMsPerTick; public static string ScanMaxWhat = "";
		/// <summary>Recent scanning-tick costs (ms, ticks with a garbage collection left out), for percentiles.</summary>
		public static readonly List<double> ScanSamples = new();
		public static double ScanPercentile(double q) { if (ScanSamples.Count == 0) return 0; var l = ScanSamples.OrderBy(x => x).ToList(); return l[Math.Min(l.Count - 1, (int)(q * l.Count))]; } public static int ScanCount; public static long ScanTickN; private static long _upkeepN;
		private static bool _wasDay; private static bool _wasBlood, _wasEclipse; private static int _wasInvasion;

		/// <summary>Global chat log (every broadcast line), read by read_chat.</summary>
		public static readonly List<(uint Tick, string From, string Text)> Chat = new();
		/// <summary>Lines ever added to <see cref="Chat"/> (the first kept line is number ChatTotal - Chat.Count): mission control reads the feed from a line number.</summary>
		public static long ChatTotal;

		public override void OnWorldLoad()
		{
			bool sp = AgentSp.WorldIsSp();
			if (!(Main.dedServ || sp) || !AgentMode.On) return;
			AgentSp.Active = sp; // single player: the client's own loop updates the world; no self-step, no stand-in, no network thread
			if (sp) { AgentMode.ApplySinglePlayer(); AgentSp.HookChat(); AgentSp.Announce = true; }
			_commander = null; Paused = false; _stepBudget = 0; NaturalTicks = SelfTicks = PausedPasses = LoopPasses = 0; Chat.Clear(); ChatTotal = 0; AgentChat.Clear(); AgentPeople.Reset(); AgentFeedback.Reset(); AgentTeam.Reset(); lock (_humans) _humans.Clear(); _attachedTo = CommanderName; _rosterSig = "";
			_lastCount = Main.GameUpdateCount;
			CommanderAt = new Vector2(Main.spawnTileX * 16f + 8f, Main.spawnTileY * 16f - 24f);
			_wasDay = Main.dayTime; _wasBlood = Main.bloodMoon; _wasEclipse = Main.eclipse; _wasInvasion = Main.invasionType;
			if (!_hooked)
			{
				_hooked = true;
				Main.OnTickForThirdPartySoftwareOnly += LoopPass;
				On_ChatHelper.BroadcastChatMessage += SpyChat;
				On_ChatHelper.BroadcastChatMessageAs += SpyChatAs;
				Terraria.On_Main.DoUpdateInWorld += HoldInWorld;
			}
			AgentRunRecorder.Begin();
			WorldUp = true;
			try { AgentHttpServer.Start(); } catch (Exception e) { Mod.Logger.Error("[AgentLink] HTTP server did not start: " + e); }
			Mod.Logger.Info($"[AgentLink] agent mode ON{(sp ? " (single player)" : "")}: port {AgentMode.Port}, self-step {AgentMode.SelfStep}, pause-on [{string.Join(",", AgentMode.PauseOn)}], scan every {AgentMode.ScanEvery} ticks, record {AgentMode.Record}");
		}

		public override void OnWorldUnload()
		{
			AgentSp.Active = false; AgentSp.PlayerPaused = false; AgentSp.Announce = false;
			if (!AgentMode.On) return;
			WorldUp = false;
			AgentRunRecorder.End();
			AgentHttpServer.Stop();
			MainThread.Clear();
			AgentRegistry.Clear();
			AgentFightWatch.Clear();
			WorldScan.Reset();
			Paused = false;
		}

		public override void Unload()
		{
			if (!_hooked) return;
			Main.OnTickForThirdPartySoftwareOnly -= LoopPass;
			_hooked = false;
		}

		// ---------------------------------------------------------------- pause
		public static void Pause(string why, bool timed = false)
		{
			if (!Paused) { Paused = true; _pauseAt = DateTime.UtcNow; PauseReason = why; _pauseTimed = timed; ModContent.GetInstance<global::Levy.Levy>().Logger.Info("[AgentLink] world PAUSED: " + why); }
			else if (!timed) _pauseTimed = false; // an explicit pause outlives the freeze-frame timeout
		}
		public static void Resume(string why)
		{
			if (!Paused) return;
			Paused = false; _stepBudget = 0; PauseReason = "";
			foreach (var a in AgentRegistry.Snapshot()) a.HoldingWorld = false;
			ModContent.GetInstance<global::Levy.Levy>().Logger.Info("[AgentLink] world RESUMED: " + why);
		}
		/// <summary>Advances a paused world by n ticks (on the following loop passes).</summary>
		public static void StepTicks(int n) { _stepBudget += Math.Max(0, n); }
		/// <summary>An agent answered (any action or resume): its freeze-frame ends; the world resumes when no agent still holds it.</summary>
		public static void AgentAnswered(Agent a)
		{
			if (!a.HoldingWorld) return;
			a.HoldingWorld = false;
			if (Paused && _pauseTimed && !AgentRegistry.Snapshot().Any(x => x.HoldingWorld)) Resume("agent " + a.Id + " answered");
		}

		// ---------------------------------------------------------------- unattended pause
		private static long _lastCallMs = Environment.TickCount64; private static int _inFlight; private static bool _unattendedLogged;
		/// <summary>Lab: pretend the last agent call was this long ago.</summary>
		public static void LabAge(int ms) => Interlocked.Exchange(ref _lastCallMs, Environment.TickCount64 - ms);
		/// <summary>An agent tool call started (a call can run for minutes; the world is attended throughout).</summary>
		public static void AgentCallBegin() { Interlocked.Increment(ref _inFlight); Interlocked.Exchange(ref _lastCallMs, Environment.TickCount64); }
		public static void AgentCallEnd() { Interlocked.Decrement(ref _inFlight); Interlocked.Exchange(ref _lastCallMs, Environment.TickCount64); }
		/// <summary>False when LEVY_AGENT_PAUSE_UNATTENDED is on and no agent call is running or has run in the last UnattendedSec seconds.</summary>
		public static bool Attended => !AgentMode.PauseUnattended || Volatile.Read(ref _inFlight) > 0 || Environment.TickCount64 - Interlocked.Read(ref _lastCallMs) < AgentMode.UnattendedSec * 1000L;
		public static long UnattendedPasses;

		/// <summary>A client is connected or joining (its socket is up, even before its first packet): the world is its, not the stand-in's.</summary>
		private static bool ClientConnected() => global::Levy.Common.Testing.WorldStep.ClientPresent();

		/// <summary>The Player object this driver dressed as the stand-in commander. Vanilla replaces slot 0's Player when a client takes it (RemoteClient.Reset), so every touch checks the object is still ours.</summary>
		private static Player _commander;
		private static bool StandInHere => _stepping && _standIn && _commander != null && ReferenceEquals(Main.player[0], _commander);
		private static bool _npcMy, _projMy;

		/// <summary>A client is here: the stand-in leaves the slot (never touches a Player a client may hold) and the world is no longer self-stepped.</summary>
		private static void RetireStandIn()
		{
			if (_commander == null) return;
			if (ReferenceEquals(Main.player[0], _commander)) { Main.player[0] = new Player { whoAmI = 0 }; }
			_commander = null; _standIn = false;
			Log("a client connected: the stand-in commander left slot 0 and the world is no longer self-stepped");
		}

		// ---------------------------------------------------------------- the loop
		private static void LoopPass()
		{
			if (!AgentMode.On) return;
			if (AgentSp.Active && !AgentSp.AsIf) { SpFrame(); return; } // single player: the client's frame pass; the upkeep follows the world tick (AgentSpSystem.PostUpdateEverything)
			if (!Main.dedServ) return;
			if (LoopPasses++ == 0) _lastCount = Main.GameUpdateCount;
			try { MainThread.Drain(); } catch (Exception e) { Log("main-thread job threw " + e.Message); }
			uint c = Main.GameUpdateCount;
			bool natural = c != _lastCount;
			if (natural) { NaturalTicks += c - _lastCount; _standIn = false; Upkeep(); }
			if (_commander != null && ClientConnected()) RetireStandIn();
			try { AgentChat.Flush(); if ((LoopPasses & 15) == 0) AttachTick(); } catch (Exception e) { Log("chat/attach threw " + e.GetType().Name + ": " + e.Message); }
			if (Paused && _pauseTimed && AgentMode.PauseTimeoutSec > 0 && (DateTime.UtcNow - _pauseAt).TotalSeconds > AgentMode.PauseTimeoutSec) Resume("freeze-frame timed out");
			bool attended = Attended;
			if (attended != !_unattendedLogged) { _unattendedLogged = !attended; Log(attended ? "an agent called again: the world runs" : $"no agent call for {AgentMode.UnattendedSec} s: the world waits (LEVY_AGENT_PAUSE_UNATTENDED)"); }
			if (!attended && !natural && AgentMode.SelfStep) { UnattendedPasses++; Thread.Sleep(1); }
			else if (!natural && AgentMode.SelfStep && !_stepping && global::Levy.Common.Testing.WorldStep.Depth == 0 && !ClientConnected())
			{
				if (!Paused || _stepBudget > 0)
				{
					if (Paused) _stepBudget--;
					SelfStep();
				}
				else PausedPasses++;
			}
			_lastCount = Main.GameUpdateCount;
		}

		// ---------------------------------------------------------------- single player
		private static bool _worldRan;
		/// <summary>True once per world update the game really ran (set by the DoUpdateInWorld detour), read and cleared by the upkeep gate.</summary>
		internal static bool TakeWorldRan() { bool r = _worldRan; _worldRan = false; return r; }

		/// <summary>Single player, once per world tick that ran: the same agent upkeep the server runs after its tick.</summary>
		internal static void SpUpkeep()
		{
			NaturalTicks++;
			try { Upkeep(); } catch (Exception e) { Log("single-player upkeep threw " + e.GetType().Name + ": " + e.Message + " @ " + (e.StackTrace ?? "").Split('\n')[0].Trim()); }
		}

		/// <summary>Single player, every client frame (also while the game is paused): the main-thread job queue, the pause flag, chat, the commander attach and the freeze-frame timeout. No world step happens here.</summary>
		internal static void SpFrame()
		{
			if (!AgentMode.On || !WorldUp) return;
			AgentSp.FrameSeen();
			try { MainThread.Drain(); } catch (Exception e) { Log("main-thread job threw " + e.Message); }
			if (AgentSp.Announce && AgentSp.IsRealSp)
			{
				AgentSp.Announce = false;
				try { Main.NewText($"[Levy] Agent mode is on: the link listens on 127.0.0.1:{AgentMode.Port}. Tokens: {AgentRunRecorder.TokenFile}" + (AgentMode.PauseOn.Length > 0 ? ". A freeze-frame ends with the \"Resume agent freeze-frame\" key." : "."), 120, 220, 255); } catch (Exception) { }
			}
			try { AgentChat.Flush(); if ((++LoopPasses & 15) == 0) AttachTick(); } catch (Exception e) { Log("chat/attach threw " + e.GetType().Name + ": " + e.Message); }
			if (Paused && _pauseTimed && AgentMode.PauseTimeoutSec > 0 && (DateTime.UtcNow - _pauseAt).TotalSeconds > AgentMode.PauseTimeoutSec) Resume("freeze-frame timed out");
		}

		/// <summary>The world is held for agents: an agent's freeze-frame, or (single player) the human's own pause.</summary>
		public static bool WorldHeld => Paused || AgentSp.PlayerPaused;

		/// <summary>Lab: one self-stepped world tick now, with agent upkeep, whatever the pause state.</summary>
		public static void LabStep() => SelfStep();

		private static void SelfStep()
		{
			_stepping = true; _standIn = true;
			global::Levy.Common.Testing.WorldStep.Holding = true; // before the stand-in is dressed: the network thread must not see an active slot with no client in the first step
			bool sp = global::Levy.Common.Util.LevyUtil.SpEmulation;
			try
			{
				global::Levy.Common.Util.LevyUtil.SpEmulation = true;
				KeepCommander();
				WorldStep.Update();
				SelfTicks++;
				Upkeep();
			}
			catch (Exception e) { Log("world step threw " + e.GetType().Name + ": " + e.Message + " @ " + (e.StackTrace ?? "").Split('\n')[0].Trim()); }
			finally { _stepping = false; global::Levy.Common.Util.LevyUtil.SpEmulation = sp; Main.netMode = NetmodeID.Server; }
		}

		/// <summary>The stand-in commander in slot 0 while no client is connected: the levies' owner, standing at base (world spawn), never a target.</summary>
		private static void KeepCommander()
		{
			Main.player[0] ??= new Player();
			Player p = Main.player[0]; _commander = p;
			if (p.name != CommanderName) { p.name = CommanderName; p.statLifeMax = 400; }
			p.active = true; p.dead = false; p.statLife = Math.Max(p.statLife, 1);
			int bt = ModContent.BuffType<global::Levy.Content.Buffs.SpectatorBuff>();
			if (!p.HasBuff(bt)) { p.position = CommanderAt - new Vector2(p.width / 2f, p.height / 2f); p.AddBuff(bt, 60 * 60 * 60); if (p.TryGetModPlayer(out global::Levy.Common.Potions.SpectatorPlayer s)) s.Anchor = p.Center; }
		}

		/// <summary>Pause with a client connected: the server still runs its loop (network, chat, our tool calls), the world part of the tick is skipped.</summary>
		private static void HoldInWorld(Terraria.On_Main.orig_DoUpdateInWorld orig, Main self, Stopwatch sw)
		{
			if (AgentMode.On && Paused && !_stepping)
			{
				if (_stepBudget > 0) _stepBudget--; else { PausedPasses++; return; }
			}
			if (AgentSp.Active) _worldRan = true;
			orig(self, sw);
		}

		public override void PostUpdatePlayers() { if (StandInHere) Main.player[0].active = true; }
		public override void PreUpdateNPCs() { _npcMy = false; if (!StandInHere) return; Main.player[0].active = true; _savedMy = Main.myPlayer; Main.myPlayer = 0; _npcMy = true; }
		public override void PostUpdateNPCs() { if (_npcMy) { Main.myPlayer = _savedMy; _npcMy = false; } }
		public override void PreUpdateProjectiles() { _projMy = false; if (!StandInHere) return; Main.player[0].active = true; _savedMy2 = Main.myPlayer; Main.myPlayer = 0; _projMy = true; }
		public override void PostUpdateProjectiles() { if (_projMy) { Main.myPlayer = _savedMy2; _projMy = false; } }
		private static int _savedMy2;

		// ---------------------------------------------------------------- agent upkeep, once per world tick
		private static void Upkeep()
		{
			long t0 = Stopwatch.GetTimestamp();
			var agents = AgentRegistry.Snapshot();
			if (agents.Count > 0)
			{
				foreach (var a in agents) { try { AgentWatch.Detect(a); } catch (Exception e) { Log("detect " + a.Id + " threw " + e.Message); } try { AgentTimers.Tick(a); } catch (Exception e) { Log("timers " + a.Id + " threw " + e.Message); } }
				long s0 = Stopwatch.GetTimestamp(); int gc0 = GC.CollectionCount(0) + GC.CollectionCount(1) + GC.CollectionCount(2);
				List<Agent> scanned = null;
				try { scanned = WorldScan.Tick(agents); } catch (Exception e) { Log("scan threw " + e.GetType().Name + ": " + e.Message + " @ " + (e.StackTrace ?? "").Split('\n')[0].Trim()); }
				double ms = (Stopwatch.GetTimestamp() - s0) * 1000.0 / Stopwatch.Frequency;
				ScanTickN++; ScanMsPerTick += (ms - ScanMsPerTick) / Math.Min(ScanTickN, 600);
				bool gc = GC.CollectionCount(0) + GC.CollectionCount(1) + GC.CollectionCount(2) != gc0;
				if (ScanTickN > 120) { if (gc) ScanMsMaxGc = Math.Max(ScanMsMaxGc, ms); else if (ms > ScanMsMax) { ScanMsMax = ms; ScanMaxWhat = $"tick {Main.GameUpdateCount}: {scanned?.Count ?? 0} agents [{string.Join(",", (scanned ?? new List<Agent>()).Select(x => x.Id))}], {WorldScan.LastClusters} clusters"; } } // the first two seconds carry one-time setup (JIT, tables); a tick with a garbage collection inside is kept apart
				if (scanned != null && scanned.Count > 0)
				{
					if (ScanTickN > 120 && !gc) { if (ScanSamples.Count >= 4000) ScanSamples.RemoveAt(0); ScanSamples.Add(ms); }
					ScanCount++; ScanMsMean += (ms - ScanMsMean) / Math.Min(ScanCount, 50);
					foreach (var a in scanned) { try { AgentWatch.AfterScan(a); } catch (Exception e) { Log("after-scan " + a.Id + " threw " + e.Message); } }
				}
				foreach (var a in agents) { try { TacticsRunner.Tick(a); } catch (Exception e) { Log("tactics " + a.Id + " threw " + e.Message); } }
				try { AgentPeople.Tick(agents); } catch (Exception e) { Log("people threw " + e.GetType().Name + ": " + e.Message + " @ " + (e.StackTrace ?? "").Split((char)10)[0].Trim()); }
				foreach (var a in agents) { try { AgentFeedback.Tick(a); } catch (Exception e) { Log("check-in " + a.Id + " threw " + e.Message); } }
				foreach (var a in agents) { try { ScriptEngine.Tick(a); } catch (Exception e) { Log("script " + a.Id + " threw " + e.GetType().Name + ": " + e.Message + " @ " + (e.StackTrace ?? "").Split('\n')[0].Trim()); try { a.Script?.Finish("stuck", "the script hit an error: " + e.Message); } catch (Exception) { } a.Script = null; } }
			}
			WorldEdges(agents);
			try { AgentRunRecorder.Tick(agents); } catch (Exception e) { Log("recorder threw " + e.Message); }
			LastUpkeepMs = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
			_upkeepN++; UpkeepMsMean += (LastUpkeepMs - UpkeepMsMean) / Math.Min(_upkeepN, 600);
		}

		/// <summary>True while the agent's body stands above the world's surface line (the game's own layer test: tile y against Main.worldSurface). Night only changes spawns there.</summary>
		public static bool OnSurface(Agent a) { var b = a?.Body; return b != null && b.FeetTile.Y < Main.worldSurface; }

		private static void WorldEdges(List<Agent> agents)
		{
			if (Main.dayTime != _wasDay)
			{
				_wasDay = Main.dayTime;
				foreach (var a in agents) AgentRegistry.Emit(a, Main.dayTime ? "daybreak" : "nightfall", Main.dayTime ? "The sun is up." : (a.Body == null || OnSurface(a)) ? "Night has fallen. On the surface, zombies and Demon Eyes come out until dawn." : "Night has fallen on the surface. Underground, nothing changes.");
			}
			Edge(ref _wasBlood, Main.bloodMoon, "Blood Moon", agents);
			Edge(ref _wasEclipse, Main.eclipse, "Solar Eclipse", agents);
			if (Main.invasionType != _wasInvasion)
			{
				string name = InvasionName(Main.invasionType == 0 ? _wasInvasion : Main.invasionType);
				foreach (var a in agents) AgentRegistry.Emit(a, Main.invasionType != 0 ? "event_start" : "event_end", Main.invasionType != 0 ? name + " is approaching!" : name + " is over.");
				_wasInvasion = Main.invasionType;
			}
		}
		private static void Edge(ref bool was, bool now, string name, List<Agent> agents)
		{
			if (was == now) return; was = now;
			foreach (var a in agents) AgentRegistry.Emit(a, now ? "event_start" : "event_end", now ? name + " has begun." : name + " is over.");
		}
		public static string InvasionName(int t) => t switch { 1 => "Goblin Army", 2 => "Frost Legion", 3 => "Pirate Invasion", 4 => "Martian Madness", _ => t == 0 ? "none" : "Invasion " + t };

		// ---------------------------------------------------------------- chat capture
		/// <summary>Set (on the calling thread only) while an agent's say or High Command's line is being broadcast, so the chat spy knows the line's speaker and its plain text.</summary>
		[ThreadStatic] public static Agent SayingAs;
		[ThreadStatic] public static string SayingPlain;
		[ThreadStatic] public static bool SayingHighCommand;

		// ChatHelper.BroadcastChatMessage is a one-line forward to BroadcastChatMessageAs(255, ...) that the JIT may inline into its callers, so the "As" hook is the one that always runs;
		// when the outer hook does run, it handles the line and the inner one stands aside (_outer), so a line is never recorded twice.
		[ThreadStatic] private static int _outer;
		private static void SpyChat(On_ChatHelper.orig_BroadcastChatMessage orig, NetworkText text, Color color, int excludedPlayer)
		{
			_outer++;
			try { orig(text, color, excludedPlayer); } finally { _outer--; }
			if (AgentMode.On) HeardServerLine(text?.ToString());
		}
		private static void SpyChatAs(On_ChatHelper.orig_BroadcastChatMessageAs orig, byte author, NetworkText text, Color color, int excludedPlayer)
		{
			orig(author, text, color, excludedPlayer);
			if (!AgentMode.On || _outer > 0) return;
			Player who = author < Main.maxPlayers ? Main.player[author] : null;
			if (who == null) { HeardServerLine(text?.ToString()); return; }
			bool human = !string.IsNullOrEmpty(who.name) && who.name != CommanderName && !ReferenceEquals(who, _commander);
			if (human) AgentSp.SpyHeardHuman();
			Heard(who.name, text?.ToString(), human ? ChatSource.Human : ChatSource.System);
		}
		/// <summary>A line with no player behind it: an agent's say or High Command's line (flagged by the caller on this thread), else the game's own text.</summary>
		private static void HeardServerLine(string text)
		{
			if (SayingAs != null) Heard(SayingAs.Name, SayingPlain, ChatSource.Agent, SayingAs);
			else if (SayingHighCommand) Heard(AgentChat.HighCommandName, SayingPlain, ChatSource.HighCommand);
			else Heard(null, text);
		}

		/// <summary>Records a chat line (message text without the speaker) and wakes agents by its source: a human's line (joined with the same player's quick follow-ups) wakes the agents it names, else all of them; an agent's line wakes only the agents it addresses with @; High Command wakes all; the game's own lines wake an agent they name.</summary>
		public static void Heard(string from, string text, ChatSource src = ChatSource.System, Agent speaker = null)
		{
			if (string.IsNullOrEmpty(text)) return;
			string shown = string.IsNullOrEmpty(from) ? text : "<" + from + "> " + text;
			lock (Chat) { Chat.Add((Main.GameUpdateCount, from ?? "", shown)); ChatTotal++; if (Chat.Count > 2000) Chat.RemoveRange(0, 500); }
			if (src == ChatSource.Agent && speaker != null) { speaker.LastSay = text; speaker.LastSayTick = Main.GameUpdateCount; }
			AgentRunRecorder.ChatLine(from, text);
			switch (src)
			{
				case ChatSource.Human: AgentChat.HumanLine(from, text); break;
				case ChatSource.Agent: AgentChat.AgentLine(speaker, text); break;
				case ChatSource.HighCommand: AgentChat.HighCommand(text); break;
				default: AgentChat.SystemLine(text); break;
			}
		}

		// ---------------------------------------------------------------- human players: who is in the world, and whose levies the agents are
		private static readonly List<(int Slot, string Name)> _humans = new();
		/// <summary>Lab: player slots that count as a human player with no client behind them (the co-op scene's stand-in for a joined player).</summary>
		public static readonly HashSet<int> FakeHumanSlots = new();
		private static string _attachedTo = CommanderName;
		public static long AttachFlips;
		public static string AttachedTo => _attachedTo;
		private static string _rosterSig = "";

		private static bool IsHumanSlot(int i)
		{
			Player p = Main.player[i];
			if (p == null || !p.active || string.IsNullOrEmpty(p.name) || p.name == CommanderName || ReferenceEquals(p, _commander)) return false;
			if (FakeHumanSlots.Contains(i)) return true;
			if (AgentSp.Active) return i == AgentSp.HumanSlot() && !global::Levy.Common.Owner.SoldierOwner.IsDummy(p); // single player: the one local player is the human
			var c = i < Netplay.Clients.Length ? Netplay.Clients[i] : null;
			return c != null && c.State == 10; // in the world, not still joining
		}

		/// <summary>Player names in the order they joined (a name stays where it first appeared while it stays in the world).</summary>
		public static List<string> HumanNames() { lock (_humans) return _humans.Select(h => h.Name).ToList(); }
		/// <summary>The human players in the world now, with their player slots, in the order they joined.</summary>
		public static List<(int Slot, string Name)> HumanSlots() { lock (_humans) return _humans.ToList(); }

		private static void TrackHumans()
		{
			lock (_humans)
			{
				for (int k = _humans.Count - 1; k >= 0; k--) { var h = _humans[k]; if (!IsHumanSlot(h.Slot) || Main.player[h.Slot].name != h.Name) _humans.RemoveAt(k); }
				for (int i = 0; i < Main.maxPlayers; i++) if (IsHumanSlot(i) && !_humans.Any(h => h.Slot == i)) _humans.Add((i, Main.player[i].name));
			}
		}

		/// <summary>While a human player is in the world (the first who joined), the agent levies are that player's levies: Levy's follow, banner and order systems find them by commander name. When the player leaves they go back to the stand-in's name.</summary>
		internal static void AttachTick()
		{
			TrackHumans();
			string want = CommanderName; int slot = -1;
			if (AgentMode.AttachCommander) lock (_humans) if (_humans.Count > 0) { want = _humans[0].Name; slot = _humans[0].Slot; }
			var roster = global::Levy.Common.Systems.RosterSystem.Instance; if (roster == null) return;
			int n = 0;
			foreach (var rec in roster.Regulars)
			{
				if (!rec.AgentMode || rec.CommanderName == want) continue;
				rec.CommanderName = want; rec.CommanderIndex = slot; n++;
				if (rec.HasBody && rec.BodyIndex >= 0 && rec.BodyIndex < Main.maxNPCs) Main.npc[rec.BodyIndex].netUpdate = true; // clients read the commander's name from the body
			}
			if (want != _attachedTo) { Log($"agent levies now belong to {want} ({n} changed)"); _attachedTo = want; AttachFlips++; }
			SendAgentRoster();
		}

		/// <summary>Tells each connected client which levy ids are agent levies (the client's right-click on one opens chat). Sent when the set or the clients change.</summary>
		private static void SendAgentRoster()
		{
			var roster = global::Levy.Common.Systems.RosterSystem.Instance; if (roster == null) return;
			var ids = roster.Regulars.Where(r => r.AgentMode).Select(r => r.Id).OrderBy(x => x).ToList();
			if (AgentSp.Active) { global::Levy.Common.Agents.Link.AgentClientTalk.Ids = new HashSet<int>(ids); _rosterSig = string.Join(",", ids); return; } // single player: no client to send to, this process is the client
			var to = new List<int>(); for (int i = 0; i < Main.maxPlayers && i < Netplay.Clients.Length; i++) { var c = Netplay.Clients[i]; if (c != null && c.IsConnected() && c.State == 10) to.Add(i); }
			string sig = string.Join(",", ids) + "|" + string.Join(",", to);
			if (sig == _rosterSig) return;
			_rosterSig = sig;
			foreach (int i in to)
			{
				var p = global::Levy.Common.Net.LevyPackets.New(global::Levy.Common.Net.LevyPacket.AgentRoster);
				p.Write(ids.Count); foreach (int id in ids) p.Write(id);
				p.Send(toClient: i);
			}
		}

		private static void Log(string s) => ModContent.GetInstance<global::Levy.Levy>().Logger.Warn("[AgentLink] " + s);
	}
}
