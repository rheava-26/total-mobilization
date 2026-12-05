using System;
using System.Collections.Generic;
using System.Text;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Levy.Common.Soldiers;
using Levy.Common.Systems;
using Levy.Common.Util;
using Levy.Content.NPCs;

namespace Levy.Common.Dialogue
{
	/// <summary>Line selection and placeholder filling, plus the small amount of runtime state the budgets need.</summary>
	public static partial class DialogueSystem
	{
		internal const int MaxBodies = 256;
		private const int Never = int.MinValue / 2;

		private static int Now => (int)Main.GameUpdateCount;
		/// <summary>True when 'last' happened less than 'cooldown' ticks before 'now'. Safe against a tick counter that restarts.</summary>
		private static bool Within(int last, int now, int cooldown) => (uint)(now - last) < (uint)cooldown;

		// ---- runtime state (all reset with the world) ----
		private static readonly Dictionary<int, int> LineUsed = new();
		private static readonly int[] LastEmote = NewTicks();
		private static readonly int[] LastChatTick = NewTicks();
		private static readonly int[] LastChatLine = new int[MaxBodies];
		private static readonly RecentLine[] Recent = new RecentLine[MaxBodies];
		// client / single player drawing: when each speaker last spawned floating text, and how tall that stack was
		private static readonly int[] FloatStackTick = NewTicks();
		private static readonly float[] FloatStackPx = new float[MaxBodies];
		private static readonly Dictionary<string, SquadClock> RegularSquads = new(StringComparer.Ordinal);
		private static readonly Dictionary<int, SquadClock> MilitiaSquads = new();

		private static readonly List<DialogueLine> Candidates = new();
		private static readonly StringBuilder Scratch = new(160);
		private static readonly Filler Fill = new();

		private struct RecentLine
		{
			public bool Valid;
			public DialogueTrigger Trigger;
			public string Line;
			public int Tick;
			public int RecordId;
			/// <summary>Repeat-cooldown id of the remembered line (-1 on a client, where the line arrives as text only).</summary>
			public int LineId;
		}

		/// <summary>Per-squad floating-text clocks. Chatter competes with everything; big moments only with each other.</summary>
		private sealed class SquadClock
		{
			public int Any = Never, Big = Never;
			/// <summary>The last big line was the generic BOSS_SIGHTED, which a boss-specific BOSS line may pre-empt.</summary>
			public bool BigWasSighted;
		}

		private static int[] NewTicks()
		{
			var a = new int[MaxBodies];
			Array.Fill(a, Never);
			return a;
		}

		public static void ResetRuntime()
		{
			LineUsed.Clear();
			Array.Fill(LastEmote, Never);
			Array.Fill(LastChatTick, Never);
			Array.Clear(LastChatLine);
			Array.Clear(Recent);
			Array.Fill(FloatStackTick, Never);
			Array.Clear(FloatStackPx);
			RegularSquads.Clear();
			MilitiaSquads.Clear();
		}

		private static SquadClock Squad(SoldierRecord rec)
		{
			SquadClock c;
			if (rec.Kind == SoldierKind.Militia)
			{
				if (!MilitiaSquads.TryGetValue(rec.HomeBarracksId, out c)) MilitiaSquads[rec.HomeBarracksId] = c = new SquadClock();
			}
			else
			{
				string key = rec.CommanderName ?? "";
				if (!RegularSquads.TryGetValue(key, out c)) RegularSquads[key] = c = new SquadClock();
			}
			return c;
		}

		// =====================================================================================================
		// Selection
		// =====================================================================================================

		/// <summary>
		/// Picks and fills a line. 'body' is the speaking soldier's body when the caller has it (else it is found through the record).
		/// Marks the line used. Returns null when nothing fits.
		/// </summary>
		internal static string Pick(DialogueTrigger trigger, SoldierRecord rec, DialogueContext ctx, SoldierNPC body, bool ignoreRepeat, int avoidId, out DialogueLine picked, bool mark = true)
		{
			switch (RiftMood.Route(trigger))
			{
				case RiftRoute.Silent: case RiftRoute.Hush: picked = null; return null;
				case RiftRoute.Chat: return PickRift(rec, ctx, body, ignoreRepeat, avoidId, out picked, mark, false);
				case RiftRoute.Camp: return PickRift(rec, ctx, body, ignoreRepeat, avoidId, out picked, mark, true);
				case RiftRoute.Flight:
					// flying under the rift: no thrill left, only this
					return PickFromPool(DialogueTable.Get(DialogueTrigger.RIFT_FLIGHT), rec, ctx, body, ignoreRepeat, avoidId, out picked, mark, true);
				case RiftRoute.Boss:
					// under the rift a boss is met grimly; a woman on a Blood Moon keeps her annoyed boss lines
					if (!RosterFacts.Grumpy(rec) && Main.rand.NextFloat() < LevyConstants.RiftBossChance)
					{
						string grim = PickFromPool(DialogueTable.Get(DialogueTrigger.RIFT_BOSS), rec, ctx, body, ignoreRepeat, avoidId, out picked, mark, true);
						if (grim != null) return grim;
					}
					break;
			}
			if (trigger == DialogueTrigger.RIFT_BLOOD && RosterFacts.Grumpy(rec)) trigger = DialogueTrigger.RIFT_ANGRY; // the Blood Moon's burst, from a woman: angry
			List<DialogueLine> pool = PoolFor(trigger, ctx);
			// A boss with no annoyed lines of its own is answered from the generic annoyed boss set, never from the normal lines.
			if (trigger == DialogueTrigger.BOSS && RosterFacts.Grumpy(rec) && !HasGrumpyLine(pool)) pool = DialogueTable.Get(DialogueTrigger.BOSS_SIGHTED);
			return PickFromPool(pool, rec, ctx, body, ignoreRepeat, avoidId, out picked, mark, GrumpyExempt(trigger));
		}

		/// <summary>
		/// Under the rift sky: the first rift pool in <see cref="RiftMood.ChatOrder"/> with a line for this speaker. The rift voice outranks the Blood Moon's annoyed set (a Blood Moon under the
		/// covered sky is no time for it), so these pools are picked grumpy-exempt.
		/// </summary>
		private static string PickRift(SoldierRecord rec, DialogueContext ctx, SoldierNPC body, bool ignoreRepeat, int avoidId, out DialogueLine picked, bool mark, bool camp)
		{
			picked = null;
			if (RiftMood.BloodNow)
			{
				// a Blood Moon under the rift: the women are angry, and many of the rest have nothing left to say
				if (RosterFacts.Grumpy(rec) && Main.rand.NextFloat() < LevyConstants.RiftAngryChance)
				{
					string angry = PickFromPool(DialogueTable.Get(DialogueTrigger.RIFT_ANGRY), rec, ctx, body, ignoreRepeat, avoidId, out picked, mark, true);
					if (angry != null) return angry;
				}
				else if (Main.rand.NextFloat() < LevyConstants.RiftHushChance)
				{
					string hush = PickFromPool(DialogueTable.Get(DialogueTrigger.RIFT_HUSH), rec, ctx, body, true, -1, out picked, false, true); // silences repeat freely
					if (hush != null) return hush;
				}
			}
			int n = RiftMood.ChatOrder(rec, body, camp);
			for (int i = 0; i < n; i++)
			{
				DialogueTrigger t = RiftMood.OrderAt(i);
				string text = PickFromPool(DialogueTable.Get(t), rec, ctx, body, ignoreRepeat, avoidId, out picked, mark, true);
				if (text == null) continue;
				if (mark && t == DialogueTrigger.RIFT_ABSENT) RiftMood.NoteAway(rec);
				return text;
			}
			return null;
		}

		/// <summary>The triggers the Blood Moon override leaves alone: the mutineers' fixed lines and the chat-log notices, which are not a levy speaking.</summary>
		internal static bool GrumpyExempt(DialogueTrigger trigger)
		{
			switch (trigger)
			{
				case DialogueTrigger.MUTINY: case DialogueTrigger.MUTINY_BEGIN: case DialogueTrigger.MUTINY_REFUSE: case DialogueTrigger.MUTINY_CALM:
				case DialogueTrigger.DEATH_MESSAGE: case DialogueTrigger.DESERTED: case DialogueTrigger.NO_ONE_LEFT:
					return true;
				default: return RiftMood.IsRift(trigger);
			}
		}

		private static bool HasGrumpyLine(List<DialogueLine> pool)
		{
			if (pool == null) return false;
			for (int i = 0; i < pool.Count; i++) if ((pool[i].Cond & LineCond.Grumpy) != 0) return true;
			return false;
		}

		/// <summary>Self-check hook: a line from a string-keyed pool (an officer's, a mutineer's) with the line that was picked, repeats allowed and nothing marked used.</summary>
		internal static string PickKey(string poolKey, SoldierRecord rec, DialogueContext ctx, out DialogueLine picked)
		{
			return PickFromPool(DialogueTable.Get(poolKey), rec, ctx, null, true, -1, out picked, false, poolKey != null && poolKey.StartsWith("MUTINY", StringComparison.OrdinalIgnoreCase));
		}

		/// <summary>Self-check hook: the filled text of one line for this speaker, or null when its conditions or placeholders do not resolve.</summary>
		internal static string RenderOne(DialogueLine line, SoldierRecord rec)
		{
			return PickFromPool(new List<DialogueLine> { line }, rec, null, null, true, -1, out _, false, false);
		}

		/// <summary>Self-check hook: as <see cref="RenderOne"/>, with a context (for {Comrade} and the like) and outside the Blood Moon override, as the rift pools are picked.</summary>
		internal static string RenderOneCtx(DialogueLine line, SoldierRecord rec, DialogueContext ctx)
		{
			return PickFromPool(new List<DialogueLine> { line }, rec, ctx, null, true, -1, out _, false, true);
		}

		/// <summary>The shared picker: filter, placeholders and repeat cooldown over an explicit pool (a trigger's, a boss's or an officer's).</summary>
		private static string PickFromPool(List<DialogueLine> pool, SoldierRecord rec, DialogueContext ctx, SoldierNPC body, bool ignoreRepeat, int avoidId, out DialogueLine picked, bool mark, bool grumpyExempt)
		{
			picked = null;
			if (pool == null) return null;
			// Blood Moon, female speaker: only the [grumpy] lines may be spoken (a pool without any stays silent for her).
			bool grumpyOnly = !grumpyExempt && RosterFacts.Grumpy(rec);
			bool plainOnly = global::Levy.Common.Compat.Wotg.AoeVoice.Active && global::Levy.Common.Compat.Wotg.AoeVoice.IsPlainPool(pool); // the Avatar of Emptiness is up: a plain callout pool gives only the lines anyone may say

			int now = Now;
			Fill.Begin(rec, ctx, body);
			Candidates.Clear();
			int totalWeight = 0;
			for (int i = 0; i < pool.Count; i++)
			{
				DialogueLine line = pool[i];
				if (grumpyOnly && (line.Cond & LineCond.Grumpy) == 0) continue;
				if (plainOnly && !global::Levy.Common.Compat.Wotg.AoeVoice.LineIsPlain(line)) continue;
				if (!FilterMatches(line.Filter, rec)) continue;
				if (line.Id == avoidId) continue;
				if (!ignoreRepeat && LineUsed.TryGetValue(line.Id, out int last) && Within(last, now, LevyConstants.LineRepeatCooldownTicks)) continue;
				if (!NpcsAlive(line)) continue;
				if (line.Cond != LineCond.None && !RosterFacts.Matches(line.Cond, rec)) continue;
				if (!Fill.Can(line.Needs)) continue;
				Candidates.Add(line);
				totalWeight += line.Filter == LineFilter.Any ? 1 : LevyConstants.DialoguePersonalityWeight;
			}
			if (Candidates.Count == 0) return null;

			int roll = Main.rand.Next(totalWeight);
			DialogueLine chosen = Candidates[Candidates.Count - 1];
			for (int i = 0; i < Candidates.Count; i++)
			{
				roll -= Candidates[i].Filter == LineFilter.Any ? 1 : LevyConstants.DialoguePersonalityWeight;
				if (roll < 0) { chosen = Candidates[i]; break; }
			}

			string text = Fill.Build(chosen);
			Candidates.Clear();
			// Safety net: a line is filtered on every placeholder it needs, so a brace here means a bug. Never show it raw.
			if (text.IndexOf('{') >= 0 || text.IndexOf('}') >= 0) return null;
			if (mark) LineUsed[chosen.Id] = now;
			picked = chosen;
			return text;
		}

		/// <summary>
		/// The pool for a trigger. BOSS uses BOSS_&lt;BossKey&gt;, and only when the table has no line for that boss at all
		/// does it fall back to the generic BOSS_SIGHTED pool.
		/// </summary>
		private static List<DialogueLine> PoolFor(DialogueTrigger trigger, DialogueContext ctx)
		{
			if (!string.IsNullOrEmpty(ctx?.PoolKey)) { var own = DialogueTable.Get(ctx.PoolKey); if (own != null) return own; }
			if (trigger == DialogueTrigger.BOSS)
			{
				string bossKey = ctx?.BossKey;
				if (!string.IsNullOrEmpty(bossKey))
				{
					var specific = DialogueTable.Get(DialogueTable.BossPrefix + bossKey);
					if (specific != null) return specific;
				}
				return DialogueTable.Get(DialogueTrigger.BOSS_SIGHTED);
			}
			return DialogueTable.Get(trigger);
		}

		private static bool FilterMatches(LineFilter filter, SoldierRecord rec)
		{
			switch (filter)
			{
				case LineFilter.Any: return true;
				case LineFilter.Veteran: return rec != null && rec.Veteran;
				default: return rec != null && (int)rec.Temperament + 1 == (int)filter;
			}
		}

		/// <summary>A line naming a town NPC only fires while every NPC it names is alive.</summary>
		private static bool NpcsAlive(DialogueLine line)
		{
			int[] types = line.NpcTypes;
			for (int i = 0; i < types.Length; i++)
				if (NPC.FindFirstNPC(types[i]) < 0) return false;
			return true;
		}

		private static string Localized(string key, string fallback)
		{
			string full = "Mods.Levy.Dialogue." + key;
			return Language.Exists(full) ? Language.GetTextValue(full) : fallback;
		}

		/// <summary>The soldier body bound to a record, if it exists on this machine.</summary>
		internal static SoldierNPC BodyOf(SoldierRecord rec)
		{
			if (rec == null || !rec.HasBody) return null;
			return Main.npc[rec.BodyIndex].ModNPC as SoldierNPC;
		}

		// =====================================================================================================
		// Placeholder filling
		// =====================================================================================================

		/// <summary>Resolves placeholder values lazily (one scan of the NPC array at most) for the candidate lines of a single Pick.</summary>
		private sealed class Filler
		{
			private SoldierRecord _rec;
			private DialogueContext _ctx;
			private SoldierNPC _body;
			private LineNeeds _resolved;
			private string _name, _comrade, _boss, _killer, _town, _wage;
			private SoldierRecord _tank, _glutton;
			private string _world, _officer;
			private string _player;
			private string _mage, _summoner, _ranger, _melee, _rogue;

			public void Begin(SoldierRecord rec, DialogueContext ctx, SoldierNPC body)
			{
				_rec = rec; _ctx = ctx; _body = body ?? BodyOf(rec);
				_resolved = LineNeeds.None;
				_name = _comrade = _boss = _killer = _town = _wage = _player = null;
				_tank = _glutton = null; _world = _officer = null;
				_mage = _summoner = _ranger = _melee = _rogue = null;
			}

			public bool Can(LineNeeds needs)
			{
				if (needs == LineNeeds.None) return true;
				for (int bit = 1; bit <= (int)LineNeeds.Rogue; bit <<= 1)
					if (((int)needs & bit) != 0 && Value((LineNeeds)bit) == null) return false;
				return true;
			}

			private string Value(LineNeeds need)
			{
				if ((_resolved & need) == 0)
				{
					_resolved |= need;
					try
					{
						switch (need)
						{
							case LineNeeds.Name: _name = NonEmpty(_rec?.Name); break;
							case LineNeeds.Comrade: _comrade = NonEmpty(_ctx?.Comrade); break; // only ever the comrade the caller names
							case LineNeeds.Boss: _boss = NonEmpty(_ctx?.Boss) ?? BossName(_ctx?.BossKey); break;
							case LineNeeds.Killer: _killer = NonEmpty(_ctx?.Killer) ?? NonEmpty(_body?.LastAttackerName); break;
							case LineNeeds.Town: _town = NonEmpty(_ctx?.Town) ?? NonEmpty(HomeTown()); break;
							case LineNeeds.Wage: _wage = NonEmpty(_ctx?.Wage) ?? WageText(); break;
							case LineNeeds.Tank: _tank = RosterFacts.DeathLeader(_rec); break;
							case LineNeeds.Glutton: _glutton = RosterFacts.KillLeader(_rec); break;
							case LineNeeds.WorldName: _world = NonEmpty(RosterFacts.WorldName()); break;
							case LineNeeds.Officer: _officer = NonEmpty(RosterFacts.OfficerName()); break;
							case LineNeeds.Mage: _mage = RosterFacts.ClassMate(_rec, RosterFacts.MateClass.Mage)?.Name; break;
							case LineNeeds.Summoner: _summoner = RosterFacts.ClassMate(_rec, RosterFacts.MateClass.Summoner)?.Name; break;
							case LineNeeds.Ranger: _ranger = RosterFacts.ClassMate(_rec, RosterFacts.MateClass.Ranger)?.Name; break;
							case LineNeeds.Melee: _melee = RosterFacts.ClassMate(_rec, RosterFacts.MateClass.Melee)?.Name; break;
							case LineNeeds.Rogue: _rogue = RosterFacts.ClassMate(_rec, RosterFacts.MateClass.Rogue)?.Name; break;
						}
					}
					catch (Exception)
					{
						// Another system is not ready (no roster, no config): the placeholder stays unfilled and its lines are skipped.
						// A bark must never throw into the soldier AI.
					}
				}
				switch (need)
				{
					case LineNeeds.Name: return _name;
					case LineNeeds.Comrade: return _comrade;
					case LineNeeds.Boss: return _boss;
					case LineNeeds.Killer: return _killer;
					case LineNeeds.Town: return _town;
					case LineNeeds.Tank: return _tank?.Name;
					case LineNeeds.Glutton: return _glutton?.Name;
					case LineNeeds.WorldName: return _world;
					case LineNeeds.Officer: return _officer;
					case LineNeeds.Mage: return _mage;
					case LineNeeds.Summoner: return _summoner;
					case LineNeeds.Ranger: return _ranger;
					case LineNeeds.Melee: return _melee;
					case LineNeeds.Rogue: return _rogue;
					default: return _wage;
				}
			}

			private static string NonEmpty(string s) => string.IsNullOrWhiteSpace(s) ? null : s;

			private string Player()
			{
				return _player ??= NonEmpty(_ctx?.Player) ?? NonEmpty(_rec?.CommanderName) ?? Localized("DefaultPlayer", "the boss");
			}

			private string HomeTown()
			{
				if (_rec == null) return null;
				var settlement = SettlementSystem.Instance;
				return settlement?.TownName(settlement.GetBarracks(_rec.HomeBarracksId));
			}

			private string WageText()
			{
				if (_rec == null) return null;
				return LevyUtil.Coins(EconomySystem.WagePerDay(_rec.Grade, false));
			}

			private static string BossName(string bossKey)
			{
				if (string.IsNullOrEmpty(bossKey)) return null;
				return NPCID.Search.TryGetId(bossKey, out int id) ? Terraria.Lang.GetNPCNameValue(id) : bossKey;
			}

			public string Build(DialogueLine line)
			{
				Scratch.Clear();
				LinePart[] parts = line.Parts;
				for (int i = 0; i < parts.Length; i++)
				{
					LinePart p = parts[i];
					switch (p.Kind)
					{
						case PlaceholderKind.Literal: Scratch.Append(p.Literal); break;
						case PlaceholderKind.Player: Scratch.Append(Player()); break;
						case PlaceholderKind.Name: Scratch.Append(_ctx != null && _ctx.Rich && _rec != null ? global::Levy.Common.Chat.LevyChatTags.NameTag(_rec) : Value(LineNeeds.Name)); break;
						case PlaceholderKind.Comrade: Scratch.Append(Value(LineNeeds.Comrade)); break;
						case PlaceholderKind.Boss: Scratch.Append(Value(LineNeeds.Boss)); break;
						case PlaceholderKind.Killer: Scratch.Append(_ctx != null && _ctx.Rich && !string.IsNullOrEmpty(_ctx.KillerRich) ? _ctx.KillerRich : Value(LineNeeds.Killer)); break;
						case PlaceholderKind.Town: Scratch.Append(Value(LineNeeds.Town)); break;
						case PlaceholderKind.Wage: Scratch.Append(Value(LineNeeds.Wage)); break;
						case PlaceholderKind.Tank: Scratch.Append(Value(LineNeeds.Tank)); break;
						case PlaceholderKind.TankDeaths: Scratch.Append(_tank?.Deaths ?? 0); break;
						case PlaceholderKind.TankHe: Scratch.Append(_tank == null ? "" : _tank.Male ? "he's" : "she's"); break;
						case PlaceholderKind.WorldName: Scratch.Append(Value(LineNeeds.WorldName)); break;
						case PlaceholderKind.Officer: Scratch.Append(Value(LineNeeds.Officer)); break;
						case PlaceholderKind.Glutton: Scratch.Append(Value(LineNeeds.Glutton)); break;
						case PlaceholderKind.GluttonKills: Scratch.Append(_glutton?.Kills ?? 0); break;
						case PlaceholderKind.Mage: Scratch.Append(Value(LineNeeds.Mage)); break;
						case PlaceholderKind.Summoner: Scratch.Append(Value(LineNeeds.Summoner)); break;
						case PlaceholderKind.Ranger: Scratch.Append(Value(LineNeeds.Ranger)); break;
						case PlaceholderKind.Melee: Scratch.Append(Value(LineNeeds.Melee)); break;
						case PlaceholderKind.Rogue: Scratch.Append(Value(LineNeeds.Rogue)); break;
						case PlaceholderKind.TownNpc:
						{
							int idx = NPC.FindFirstNPC(p.NpcType);
							Scratch.Append(idx >= 0 ? Main.npc[idx].GivenOrTypeName : "");
							break;
						}
					}
				}
				return Scratch.ToString();
			}
		}
	}
}
