using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Boss;
using Levy.Common.Globals;
using Levy.Common.Observe;
using Levy.Common.Systems;
using Levy.Common.Util;
using Levy.Content.NPCs;

namespace Levy.Common.Recording
{
	/// <summary>
	/// Fight recorder: samples the commander (a Player), every boss part, nearby hostile projectiles and every levy body at 30 Hz into a JSON-lines file.
	/// Off by default; while off the only cost is one static bool test per tick (<see cref="FightRecSystem"/>). Reads public state only and changes nothing in the game.
	/// </summary>
	internal static class FightRecorder
	{
		public static bool On;
		public const int SampleEvery = 2, MaxTicks = 10 * 60 * 60, GraceTicks = 90, HeadlessGraceTicks = 40, ProjRangePx = 400 * 16, LevyRangePx = 120 * 16, MaxProj = 500;
		public const int ArenaW = 200, ArenaH = 120;
		/// <summary>Format 4 terrain growth: tiles around any recorded entity that get captured, the step the captured area grows in, and the largest area one recording may cover.</summary>
		public const int GrowMargin = 24, GrowStep = 20, MaxCoverW = 1600, MaxCoverH = 700, MaxCoverTiles = 600000, EntityReachX = 400, EntityReachY = 250, EndGapTicks = 20;
		public const int CamMaxW = 420, CamMaxH = 260, CamNearTiles = 160;

		/// <summary>Override for the output folder (synthetic test). Null = the tModLoader save folder.</summary>
		public static string OutDirOverride;
		/// <summary>null = gzip (.levyrec) unless a headless harness or an output-folder override asked for plain .jsonl; true / false force it (self-checks).</summary>
		public static bool? GzipOverride;
		/// <summary>Largest compressed size of one recording (0 = the config's MaxFileSizeMB). The writer flags it and the recorder stops.</summary>
		public static long MaxFileBytes;
		/// <summary>Largest total of the recording folder, applied after each recording is saved (0 = the config's MaxFolderSizeMB).</summary>
		public static long MaxFolderBytes;
		/// <summary>0 = started by hand (/levyrec) or by a harness; 1 = automatic, boss fights; 2 = automatic, all fights. Automatic recordings stop 5 s after the boss is gone and may run 20 minutes.</summary>
		public static int AutoKind;
		private static int _auto;
		/// <summary>True while a recording is running, once a boss has been seen in it.</summary>
		public static bool BossSeen => _bossSeen;
		/// <summary>0 manual / harness, 1 automatic boss fights, 2 automatic all fights, for the recording now running.</summary>
		public static int Auto => _auto;
		public const int AutoGraceTicks = 300, AutoMaxTicks = 20 * 60 * 60, MinKeepTicks = 300;
		/// <summary>Self-check: finish the file on the calling thread, never in the background.</summary>
		public static bool ForceSync;
		/// <summary>Extra header fields (raw JSON members starting with a comma) the caller adds, e.g. the trigger.</summary>
		public static string HeaderExtra = "";
		private static bool _gzip;
		private static DateTime _startWall;
		private static int _cmdDeaths; private static bool _pDead;
		/// <summary>Tick of the commander's latest fall (-1 none), and the tick of the fight's final boss end with whether she was dead then.</summary>
		private static int _lastDeathTick = -1, _endTick = -1; private static bool _endDead;
		private static int _lastDmgFlush;
		private sealed class DmgAcc { public long Dmg; public int Hits, Crits; }
		private static readonly Dictionary<string, DmgAcc> _dmg = new();
		private static long _dmgBoss, _dmgAll;
		/// <summary>The last header written (the self-check parses it back).</summary>
		public static string LastHeader { get; private set; }
		/// <summary>What the last Stop decided (self-check): the final path.</summary>
		public static string LastResult { get; private set; }
		/// <summary>Synthetic test only: a client-less server keeps flipping the stand-in player inactive.</summary>
		public static bool IgnoreInactive;

		private static RecWriter _w;
		private static Player _cmd;
		private static string _path, _boss = "none";
		private static int _startTick, _frames, _events, _lastBossSeen, _bossesSeen;
		private static bool _bossSeen;
		// previous-sample state, for edge detection
		private static int _pJump, _pAnim, _pDashDelay, _pTimeDash;
		private static bool _pFly, _pHookOut, _pHookAtt;
		private static readonly Dictionary<int, bool> _pXJump = new();
		private static readonly HashSet<int> _nonWeapons = new();
		private static readonly Dictionary<int, string> _items = new(), _npcs = new(), _projs = new(), _buffs = new(), _soldiers = new();
		private static int[] _accLast = new int[10];
		private static readonly HashSet<int> _bossIdsSeen = new();

		// ---- format 2: levy health, hits, deaths and the boss's current target
		/// <summary>Headless auto-recording (LEVY_REC_DIR): the stand-in player may flip inactive, and the grace after the boss is gone is short so the next trial gets its own file.</summary>
		public static bool Headless;
		private static Dictionary<string, string> _meta;
		private static string _fileBase;
		private static int _bossGoneTick;
		/// <summary>Format 13: the boss whose target and life the fight's target counts, tgt events and bph milestones follow: the fight boss that owns the largest life pool (a worm's head, Ares rather than his arms, any mech rather than
		/// Draedon's own NPC), re-chosen every sample. -1 none.</summary>
		private static int _aimWho = -1;
		/// <summary>Format 13 row coding (gzip recordings; plain harness files keep plain rows). Reset at every part.</summary>
		private static RowCodec _codec;
		/// <summary>A compressed part passing this size goes on in NAME_part2.levyrec (format 13). Under the 10 MB a file share can fetch; the writer checks it at each flush (every 2 s).</summary>
		public const long PartBytes = 9L * 1000 * 1000;
		/// <summary>Self-check: a small part size so a short fight splits. 0 = <see cref="PartBytes"/>.</summary>
		public static long PartBytesOverride;
		private static int _parts;
		/// <summary>Levies this close (tiles) to the commander or a fight boss are "in the arena" (bph.army; the report applies the same rule to the frames).</summary>
		public const int ArenaRangeTiles = FightRecFormat.ArenaRangeTiles;
		/// <summary>Highest spawn serial alive when the recording started. A boss-like NPC with a HIGHER serial was spawned afterwards; serial 0 (a worm segment that became a head: SetDefaults resets its tag) and a lower one belong to this fight.</summary>
		private static int _startMaxSerial;
		/// <summary>
		/// THE ENCOUNTER RULE (headless, recmulti): the spawn serials of this fight's bosses. A boss spawned after the start joins the fight when it appears while a boss of the fight still stands (Anahita's Leviathan, which a projectile summons;
		/// the Exo Mechs, which call each other in with NPC.SpawnOnPlayer; a second boss summoned mid-fight). Only a boss that appears once every boss of the fight is gone is the next fight. Before this, the first boss seen leaving with any
		/// newer-serial boss in the world ended the file as "next fight started", which cut Leviathan and Anahita at Anahita's death.
		/// </summary>
		private static readonly HashSet<int> _fightSerials = new();
		/// <summary>
		/// ONE FIGHT PER FILE for an automatic recording on a player's own game, where no spawn serials exist (the serial tag runs only in harness and self-check worlds): the boss TYPES of this fight. A boss of a type not seen yet that
		/// stands while a boss of the fight stands joins it (the Exo Mechs calling each other in, Anahita's Leviathan); one that stands once every boss of the fight is gone is the next fight, and the file ends as "next fight started" at
		/// once instead of waiting out the grace, so a boss rush (several bosses killed back to back) is one file per boss. A manual recording (/levyrec) is the player's choice and is never cut.
		/// </summary>
		private static readonly HashSet<int> _fightTypes = new();
		private static bool TypeRule => _auto != 0 && !Headless;
		private static int _nextFightTicks;
		private static bool IsNewFightType(NPC n) => !_fightTypes.Contains(n.type);
		/// <summary>What this recording is (hdr.category, final in end.category): boss (a boss fight), pvp (levy against levy), test (a harness or lab run), event (EventRecorder), other (no boss: an army skirmish, a manual recording with no boss in it).</summary>
		private static string _category = "boss";
		internal static string StartCategory(Dictionary<string, string> meta)
		{
			string v = null;
			if (meta != null && meta.TryGetValue("category", out v) && !string.IsNullOrEmpty(v)) return v;
			if (meta != null && meta.TryGetValue("pvp", out v) && v == "1") return "pvp";
			if (Headless) return "test";
			if (meta != null && meta.TryGetValue("source", out v) && v != null && (v.Contains("lab") || v.Contains("harness") || v.Contains("check"))) return "test";
			if (meta != null && meta.TryGetValue("trigger", out v) && v == "army") return "other";
			return "boss";
		}
		/// <summary>The category the end record carries: a recording that never met a boss is "other" whatever it was started as, except pvp, test and event, which say what they are.</summary>
		internal static string EndCategory() => _category == "boss" && _bossesSeen == 0 ? "other" : _category;
		private static bool IsNewFightSerial(NPC n) { int sr = FightRecSpawnTag.SerialOf(n); return sr > _startMaxSerial && !_fightSerials.Contains(sr); }
		/// <summary>The fight's last boss is gone, but a no-damage projectile one of its bosses made is still out (Anahita's LeviathanSpawner calls the Leviathan 405 ticks after she makes it): the end waits for it, at most this long.</summary>
		public const int SpawnerHoldTicks = 600;
		private static bool FightSpawnerPending()
		{
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile pr = Main.projectile[i];
				if (!pr.active || pr.friendly || pr.damage > 0) continue;
				int sr = FightRecProjSerial.SerialOf(pr);
				if (sr > 0 && _fightSerials.Contains(sr)) return true;
			}
			return false;
		}
		private static int _tkNone, _tkPlayer, _tkLevy, _tkSpite, _lastTk = -1, _lastTl = int.MinValue, _levyHits, _levyDeaths;
		private sealed class LTrack { public int Life, Max; public float X, Y; public int Who; public bool Seen; }
		private static readonly Dictionary<int, LTrack> _lt = new();
		private static readonly HashSet<int> _deadNoted = new();
		private static readonly HashSet<int> _bossTypes = new();
		private static readonly Dictionary<int, (uint tick, int proj)> _projHit = new();
		private static readonly List<int> _gone = new();
		private static readonly Dictionary<int, string> _lbuf = new();
		private static readonly Dictionary<int, int> _lgear = new();
		private static readonly Dictionary<int, string> _prefixes = new();
		private static int _cmdGear = int.MinValue;
		/// <summary>Format 15 frame key z (lines and links of hostile projectiles). LEVY_RECLINES=0 turns it off (A/B of the recording cost).</summary>
		public static bool LineKeys = Environment.GetEnvironmentVariable("LEVY_RECLINES") != "0";
		public const int AddRangePx = 600 * 16, MaxAdds = 400, MaxHitboxes = 900, MaxCmdProj = 300, MaxMinionRows = 100, MaxTraceRows = 300;
		/// <summary>Summon A/B harness (IdentityWorldCheck.SummonAB): the levies' friendly shots go into the frame key m as well (format 14 normally keeps only their minions and sentries there), so a viewer can draw "its shots".</summary>
		public static bool SummonTrace;
		/// <summary>Summon A/B harness: NPC slots the recorder treats as fight bosses although they are not (the pinned dummies of the A/B), so they are drawn with a life bar and a recording has a target to show.</summary>
		public static readonly HashSet<int> TraceTargets = new();

		/// <summary>
		/// A projectile that is the commander's own (format 11 frame key c): owned by his player slot, friendly or a minion / sentry, not a grappling hook, not a pet or light with no damage, and not the army's. Soldier shots, officer and summoned-unit bolts and
		/// drone shots all carry the commander's slot too; the tag's soldier index, commander credit, drone flag and source NPC, and <see cref="Levy.Common.Mark.MarkSystem.IsArmyProjectile"/>, tell them apart.
		/// </summary>
		internal static bool IsCommanderShot(Projectile pr, Player cmd)
		{
			if (pr == null || !pr.active || pr.hostile || pr.owner != cmd.whoAmI || pr.aiStyle == 7) return false;
			if (!pr.friendly && !pr.minion && !pr.sentry) return false;
			if (pr.damage <= 0 && !pr.minion && !pr.sentry) return false;
			if (pr.TryGetGlobalProjectile(out global::Levy.Common.Globals.SoldierProjectileTag tag) && (tag.IsSoldierShot || tag.CommanderIndex >= 0 || tag.DroneShot || tag.SourceNpcIndex >= 0)) return false;
			return !global::Levy.Common.Mark.MarkSystem.IsArmyProjectile(pr);
		}
		/// <summary>Format 15 "expires": the recording tick a projectile runs out (its timeLeft counts down once per update, extra updates included). A projectile's expiry stays the same sample after sample, so the row coder writes nothing for it; a counting-down timeLeft would cost a number on every row of every sample.</summary>
		internal static double Expires(Projectile pr, int el) => el + pr.timeLeft / (double)(1 + Math.Max(0, pr.extraUpdates));
		/// <summary>Format 14 kind of a projectile row (c field 8, m field 9): 1 minion, 2 sentry, 4 anything else (a shot).</summary>
		internal static int ProjKind(Projectile pr) => pr.minion ? 1 : pr.sentry ? 2 : 4;
		/// <summary>Format 7 hitbox rows: whoAmI -> hash of the definition (type, width, height, realLife, flags) last written in full; a row for an unchanged NPC is just [id,x,y].</summary>
		private static readonly Dictionary<int, long> _hbDef = new();
		private static readonly HashSet<int> _inA = new();

		// ---- format 4: terrain that follows the fight, static camera view, boss death / despawn
		private static int _cx0, _cy0, _cx1, _cy1, _chunks, _coverTiles, _startCx, _startCy;
		private static bool _hasCover;
		private static int _ex0, _ey0, _ex1, _ey1;
		private static string _camName;
		private static int _camId = -1;
		private sealed class BTrack { public int Mil; public int Born, Owner; public bool Hook; public int Slot, Type, Serial, Life, Max; public float X, Y; public bool Seen; public string Name; public int HitT = -1, HitDmg, HitType = -1; public string HitSrc = "other", HitName = ""; }
		private static readonly Dictionary<int, BTrack> _bt = new();
		private static readonly Dictionary<int, (int tick, int dmg, string src, int type, string name)> _bhook = new();
		/// <summary>Slot -> tick of the last GlobalNPC.OnKill (the game's death path, loot included) of a fight boss in that slot (_bkilled) or of any NPC whose realLife pool owner is that slot (_bkillOwner).
		/// A kill only counts for a track born at or before that tick, so a slot reused later is not read as killed.</summary>
		private static readonly Dictionary<int, int> _bkilled = new();
		private static readonly Dictionary<int, int> _bkillOwner = new();
		private static readonly List<(BTrack t, bool killed, int tick)> _bpend = new();
		private static readonly List<int> _bgone = new();
		private static bool _bAlive;
		private static string _outcome = "none";

		public static string Path => _path;
		public static int Elapsed => (int)(Main.GameUpdateCount - (uint)_startTick);

		private static string Names(Dictionary<int, string> d)
		{
			var sb = new StringBuilder("{"); bool first = true;
			foreach (var kv in d) { if (!first) sb.Append(','); first = false; sb.Append('"').Append(kv.Key).Append("\":").Append(FightRecFormat.Esc(kv.Value)); }
			return sb.Append('}').ToString();
		}

		/// <summary>
		/// NPCs of an event, not of a boss fight: the four Celestial Pillars (the Lunatic Cultist's death calls them and they stand for as long as the player likes), the Martian Saucer with its turrets, cannons and core, the Flying Dutchman and its cannons,
		/// and the Pumpkin Moon / Frost Moon wave bosses. They are never a fight boss and never a part of one: they do not start a boss recording, keep one running, merge into one, or name one (their hitboxes and attacks still show as adds and
		/// in the hitbox key s). Betsy, the Dreadnautilus, Mothron and the like are not on the list: they are ordinary fights.
		/// </summary>
		private static readonly HashSet<int> EventNpcTypes = new()
		{
			NPCID.LunarTowerSolar, NPCID.LunarTowerVortex, NPCID.LunarTowerNebula, NPCID.LunarTowerStardust,
			NPCID.MartianSaucer, NPCID.MartianSaucerTurret, NPCID.MartianSaucerCannon, NPCID.MartianSaucerCore,
			NPCID.PirateShip, NPCID.PirateShipCannon,
			NPCID.MourningWood, NPCID.Pumpking, NPCID.PumpkingBlade, NPCID.Everscream, NPCID.IceQueen, NPCID.SantaNK1,
		};
		internal static bool IsEventNpc(int type) => EventNpcTypes.Contains(type);

		/// <summary>
		/// A boss for recording purposes. Vanilla Eater of Worlds never has NPC.boss set while it lives (the flag is raised only on the last segment's death, NPC.DropEoWLoot),
		/// so the head is recognised by NPCID.Sets.ShouldBeCountedAsBoss / the main-boss list; a modded worm head that owns its segments' life (realLife == itself) and has a boss map icon counts too.
		/// </summary>
		internal static bool IsFightBoss(NPC n)
		{
			if (TraceTargets.Count > 0 && TraceTargets.Contains(n.whoAmI)) return true;
			if (IsEventNpc(n.type)) return false;
			if (n.boss || NPCID.Sets.ShouldBeCountedAsBoss[n.type] || BossRule.IsMainBossType(n.type)) return true;
			return n.realLife == n.whoAmI && NPCID.Sets.BossHeadTextures[n.type] >= 0;
		}

		internal static bool IsBossOrPart(NPC n)
		{
			if (TraceTargets.Count > 0 && TraceTargets.Contains(n.whoAmI)) return true;
			if (IsEventNpc(n.type)) return false;
			if (n.boss || NPCID.Sets.ShouldBeCountedAsBoss[n.type]) return true;
			if (n.realLife >= 0 && n.realLife < Main.maxNPCs && Main.npc[n.realLife].active && Main.npc[n.realLife].boss) return true;
			foreach (int t in LevyConstants.Targeting.BossPartTypes) if (t == n.type) return true;
			return BossRule.IsMainBoss(LevyUtil.RootNpc(n));
		}

		// ------------------------------------------------------------------------------------------ naming a fight with several main bosses
		/// <summary>The main bosses of this fight so far, one entry per boss name (a worm's segments share a name), in the order they appeared.</summary>
		private static readonly List<(int type, string name)> _fightBosses = new();

		/// <summary>A boss that appeared: remembered once per name, and the fight's name is worked out again from everyone seen so far (the first boss alone names a one-boss fight).</summary>
		/// <summary>The name a recording gives an NPC. Nameless Deity's display name is random glitch text (a new one every time it is read), which would fill the names table with a different string each call; an NPC whose name carries two or more characters of the
		/// Latin Extended-B / IPA blocks (where the glitch alphabet lives) is named for its class instead ("NamelessDeityBoss" becomes "Nameless Deity").</summary>
		internal static string NpcName(NPC n)
		{
			string s = n.FullName;
			if (s == null || n.ModNPC == null) return s;
			int odd = 0; foreach (char c in s) if (c >= 0x180 && c <= 0x2FF) odd++;
			if (odd < 2) return s;
			string cn = n.ModNPC.Name ?? s;
			if (cn.EndsWith("Boss") && cn.Length > 4) cn = cn.Substring(0, cn.Length - 4);
			var sb = new StringBuilder();
			for (int i = 0; i < cn.Length; i++) { if (i > 0 && char.IsUpper(cn[i]) && !char.IsUpper(cn[i - 1])) sb.Append(' '); sb.Append(cn[i]); }
			return sb.ToString();
		}

		private static void NoteFightBoss(NPC n)
		{
			string nm = NpcName(n);
			bool known = false;
			foreach (var b in _fightBosses) if (b.type == n.type || b.name == nm) { known = true; break; }
			if (!known) _fightBosses.Add((n.type, nm));
			_bossNameSeen = FightName(_fightBosses);
		}

		/// <summary>The names a fight goes by: one per distinct boss name in the order seen, with the two Twins folded into "The Twins". A lone Retinazer or Spazmatism (the other not in the fight) keeps its own name.</summary>
		internal static List<string> FightNames(List<(int type, string name)> bosses)
		{
			var names = new List<string>();
			if (bosses == null) return names;
			bool ret = false, spaz = false, twinsDone = false;
			foreach (var b in bosses) { if (b.type == NPCID.Retinazer) ret = true; else if (b.type == NPCID.Spazmatism) spaz = true; }
			foreach (var b in bosses)
			{
				if (ret && spaz && (b.type == NPCID.Retinazer || b.type == NPCID.Spazmatism)) { if (!twinsDone) { names.Add("The Twins"); twinsDone = true; } continue; }
				if (!string.IsNullOrWhiteSpace(b.name) && !names.Contains(b.name)) names.Add(b.name);
			}
			return names;
		}

		/// <summary>What a fight is called: the boss's name, "The Twins" for the two of them, and for any other several main bosses all of them ("A and B", "A, B and C"). Null when there are none.</summary>
		internal static string FightName(List<(int type, string name)> bosses)
		{
			var names = FightNames(bosses);
			if (names.Count == 0) return null;
			if (names.Count == 1) return names[0];
			return string.Join(", ", names.GetRange(0, names.Count - 1)) + " and " + names[names.Count - 1];
		}

		private static string SafeName(string s)
		{
			var sb = new StringBuilder();
			foreach (char c in s ?? "") sb.Append(char.IsLetterOrDigit(c) ? c : '_');
			return sb.Length == 0 ? "none" : sb.ToString();
		}

		/// <summary>The folder a recording goes in: the harness override, else the config's folder (default Levy/Recordings in the save folder), falling back to the default with a chat warning. Null when nothing is writable.</summary>
		internal static string Dir(out string warn)
		{
			warn = null;
			if (OutDirOverride != null)
			{
				try { Directory.CreateDirectory(OutDirOverride); return OutDirOverride; }
				catch (Exception e) { warn = e.Message; return null; }
			}
			string cfg = FightRecAuto.TestFolder; if (cfg == null) { try { cfg = FightRecConfig.Get?.RecordingFolder; } catch { } }
			string d = FightRecFolder.Resolve(cfg, FightRecAuto.TestDefaultDir ?? FightRecFolder.DefaultDir, out warn);
			if (warn != null) FightRecAuto.Post(warn, true);
			return d;
		}

		internal static long ConfigFileBytes() { try { return Math.Max(1, FightRecConfig.Get?.MaxFileSizeMB ?? 200) * 1048576L; } catch { return 200L * 1048576; } }
		internal static long ConfigFolderBytes() { try { return Math.Max(1, FightRecConfig.Get?.MaxFolderSizeMB ?? 2048) * 1048576L; } catch { return 2048L * 1048576; } }

		/// <summary>Damage-class word of an item or projectile: summon, magic, ranged, melee (whips count as summon), else the class's own name lower-cased ("rogue", "throwing").</summary>
		internal static string ClassName(DamageClass dc)
		{
			if (dc == null) return "other";
			try
			{
				if (dc.CountsAsClass(DamageClass.Summon)) return "summon";
				if (dc.CountsAsClass(DamageClass.Magic)) return "magic";
				if (dc.CountsAsClass(DamageClass.Ranged)) return "ranged";
				if (dc.CountsAsClass(DamageClass.Melee)) return "melee";
				string n = dc.Name ?? ""; if (n.EndsWith("DamageClass")) n = n.Substring(0, n.Length - 11);
				return n.Length == 0 || n == "Default" || n == "Generic" ? "other" : n.ToLowerInvariant();
			}
			catch { return "other"; }
		}

		private static string ItemIds(Item[] arr, int from, int to)
		{
			var sb = new StringBuilder("["); bool first = true;
			for (int i = from; i < to && i < arr.Length; i++)
			{
				Item it = arr[i]; if (it == null || it.IsAir) continue;
				if (!_items.ContainsKey(it.type)) _items[it.type] = it.Name;
				if (!first) sb.Append(','); first = false; sb.Append(it.type);
			}
			return sb.Append(']').ToString();
		}

		/// <summary>The commander's loadout at the start, as one header member: life, mana, defense, armor, accessories, the hotbar and the ammo slots (item ids; the names table at the end of the file resolves them).</summary>
		private static string CommanderSummary(Player p)
		{
			try
			{
				return "{\"life\":" + p.statLifeMax2 + ",\"mana\":" + p.statManaMax2 + ",\"defense\":" + (int)p.statDefense + ",\"armor\":" + ItemIds(p.armor, 0, 3) + ",\"accessories\":" + ItemIds(p.armor, 3, 10)
					+ ",\"hotbar\":" + ItemIds(p.inventory, 0, 10) + ",\"ammo\":" + ItemIds(p.inventory, 54, 58) + "}";
			}
			catch { return "{}"; }
		}

		/// <summary>The army at the start: how many levies stand in the world, split by the damage class of their main weapon and by grade, plus the most common weapons (item ids).</summary>
		internal static string ArmySummary(Dictionary<int, string> items = null)
		{
			try
			{
				var cls = new Dictionary<string, int>(); var grades = new Dictionary<string, int>(); var weapons = new Dictionary<int, int>(); int n = 0, hp = 0;
				for (int i = 0; i < Main.maxNPCs; i++)
				{
					NPC b = Main.npc[i];
					if (!b.active || !(b.ModNPC is SoldierNPC s) || s.Record == null) continue;
					n++; hp += b.lifeMax;
					Item wpn = s.Record.Gear?.Weapon;
					string c = wpn != null && !wpn.IsAir ? ClassName(wpn.DamageType) : "unarmed";
					cls[c] = cls.TryGetValue(c, out int v) ? v + 1 : 1;
					string g = s.Record.Grade.ToString(); grades[g] = grades.TryGetValue(g, out v) ? v + 1 : 1;
					if (wpn != null && !wpn.IsAir) { weapons[wpn.type] = weapons.TryGetValue(wpn.type, out v) ? v + 1 : 1; var names = items ?? _items; if (!names.ContainsKey(wpn.type)) names[wpn.type] = wpn.Name; }
				}
				var top = new List<KeyValuePair<int, int>>(weapons); top.Sort((a, b2) => b2.Value.CompareTo(a.Value));
				var sb = new StringBuilder("{\"n\":" + n + ",\"avgLife\":" + (n > 0 ? hp / n : 0) + ",\"classes\":{");
				bool first = true; foreach (var kv in cls) { if (!first) sb.Append(','); first = false; sb.Append(FightRecFormat.Esc(kv.Key)).Append(':').Append(kv.Value); }
				sb.Append("},\"grades\":{"); first = true; foreach (var kv in grades) { if (!first) sb.Append(','); first = false; sb.Append(FightRecFormat.Esc(kv.Key)).Append(':').Append(kv.Value); }
				sb.Append("},\"weapons\":["); for (int i = 0; i < top.Count && i < 12; i++) { if (i > 0) sb.Append(','); sb.Append('[').Append(top[i].Key).Append(',').Append(top[i].Value).Append(']'); }
				return sb.Append("]}").ToString();
			}
			catch { return "{}"; }
		}

		// ---- format 10: Calamity's stealth, the commander's death source, boss life milestones
		private static bool _calOn;
		private static int _killTick = -100000, _kn = -1, _kp = -1, _ko = -1, _kd; private static string _kc;

		/// <summary>0 not a stealth strike, 1 Calamity flagged it a stealth strike, 2 it came out of one (a spawned projectile). Without Calamity always 0.</summary>
		internal static int StealthKind(Projectile p)
		{
			try { bool s = global::Levy.Common.Testing.HarnessCalamityProbe.IsStealthStrike(p, out bool sub); return s ? 1 : sub ? 2 : 0; }
			catch (Exception) { return 0; }
		}

		/// <summary>Once a second: the commander's stealth bar (a Calamity rogue wearing the set; the bar does not exist otherwise).</summary>
		private static void StealthSample(Player p)
		{
			if (!_calOn) return;
			try
			{
				float[] st = global::Levy.Common.Testing.HarnessCalamityProbe.Stealth(p);
				if (st == null || st[1] <= 0f) return;
				int pct = (int)Math.Round(100f * Math.Min(1f, Math.Max(0f, st[0] / st[1])));
				Ev("stl", ("s", pct.ToString()), ("m", ((int)Math.Round(st[1] * 100f)).ToString()));
			}
			catch (Exception) { }
		}

		/// <summary>The line-breaking warning was shown: why, and the army at that moment (levies near the commander, how many shaken or routed, how many fallen so far).</summary>
		public static void NoteWarning(string why, int n, int broken, int deaths)
		{
			if (!On || _w == null) return;
			Ev("lbw", ("why", FightRecFormat.Esc(why ?? "")), ("n", n.ToString()), ("broken", broken.ToString()), ("deaths", deaths.ToString()));
		}

		/// <summary>ModPlayer.Kill of the commander: what the game says killed it. The cdeath event written a tick later carries it.</summary>
		public static void NoteKill(Player p, double damage, Terraria.DataStructures.PlayerDeathReason r)
		{
			if (!On || p != _cmd || r == null) return;
			try
			{
				_killTick = Elapsed; _kd = (int)Math.Round(damage); _kc = null; _kn = -1; _kp = -1; _ko = r.SourceOtherIndex;
				int ni = r.SourceNPCIndex; if (ni >= 0 && ni < Main.maxNPCs) { _kn = Main.npc[ni].type; _npcs[_kn] = NpcName(Main.npc[ni]); }
				if (r.SourceProjectileType > 0) { _kp = r.SourceProjectileType; if (!_projs.ContainsKey(_kp)) _projs[_kp] = Lang.GetProjectileName(_kp).Value; }
				if (_kn < 0 && _kp <= 0 && _ko < 0) { string t = r.GetDeathText(p.name).ToString(); _kc = t; }
			}
			catch (Exception) { }
		}

		/// <summary>An item that fired or landed a hit: its name, and whether it is a usable weapon (damage and a use style, not an accessory). The names record lists the rest as nonweapons so the report groups their hits as accessory effects.</summary>
		private static void NoteSrcItem(int type)
		{
			if (type <= 0) return;
			if (!_items.ContainsKey(type)) _items[type] = Lang.GetItemNameValue(type);
			try { Item it = ContentSamples.ItemsByType[type]; if (it.accessory || it.damage <= 0 || it.useStyle <= 0) _nonWeapons.Add(type); } catch { }
		}

		/// <summary>One hit on a boss (or its parts) or on an add, from the GlobalNPC hooks: who dealt it (cmd, levy, drone, other), its damage class, the item or projectile, the damage actually done. Added up and written once a second as dmg events.</summary>
		internal static void NoteDamage(NPC npc, Player byPlayer, Projectile proj, Item item, int dmg, bool crit = false)
		{
			if (!On || dmg <= 0 || npc == null) return;
			try
			{
				bool boss = IsBossOrPart(npc);
				string owner, cls, kind; int type; int srcItem = 0, ss = 0;
				if (proj != null)
				{
					proj.TryGetGlobalProjectile(out SoldierProjectileTag tag);
					if (tag != null && tag.SoldierIndex >= 0) owner = "levy";
					else if (tag != null && tag.DroneShot) owner = "drone";
					else if (tag != null && tag.CommanderIndex >= 0) owner = "levy";
					else if (_cmd != null && proj.owner == _cmd.whoAmI) owner = "cmd";
					else owner = "other";
					cls = ClassName(proj.DamageType); kind = "proj"; type = proj.type;
					if (!_projs.ContainsKey(type)) _projs[type] = Lang.GetProjectileName(type).Value;
					if (owner == "cmd" && proj.TryGetGlobalProjectile(out FightRecProjTag pt) && pt.SrcItem > 0) { srcItem = pt.SrcItem; NoteSrcItem(srcItem); }
					if (_calOn && (owner == "cmd" || owner == "levy")) ss = StealthKind(proj);
				}
				else
				{
					owner = byPlayer != null && global::Levy.Common.Owner.SoldierOwner.IsDummy(byPlayer) ? "levy" : byPlayer != null && byPlayer == _cmd ? "cmd" : "other";
					cls = ClassName(item?.DamageType); kind = "item"; type = item != null ? item.type : 0; srcItem = type;
					if (item != null && !_items.ContainsKey(type)) _items[type] = item.Name;
					if (item != null) NoteSrcItem(type);
				}
				string key = owner + "|" + cls + "|" + kind + "|" + type + "|" + (boss ? 1 : 0) + "|" + srcItem + "|" + ss;
				if (!_dmg.TryGetValue(key, out var a)) _dmg[key] = a = new DmgAcc();
				a.Dmg += dmg; a.Hits++; if (crit) a.Crits++; _dmgAll += dmg; if (boss) _dmgBoss += dmg;
			}
			catch { }
		}

		private static void FlushDmg(int el, bool force)
		{
			if (_dmg.Count == 0) { _lastDmgFlush = el; return; }
			if (!force && el - _lastDmgFlush < 60) return;
			_lastDmgFlush = el;
			var sb = new StringBuilder("["); bool first = true;
			foreach (var kv in _dmg)
			{
				string[] k = kv.Key.Split('|');
				if (!first) sb.Append(','); first = false;
				sb.Append('[').Append(FightRecFormat.Esc(k[0])).Append(',').Append(FightRecFormat.Esc(k[1])).Append(',').Append(FightRecFormat.Esc(k[2])).Append(',').Append(k[3]).Append(',').Append(k[4]).Append(',').Append(kv.Value.Dmg).Append(',').Append(kv.Value.Hits).Append(',').Append(k[5]).Append(',').Append(k[6]).Append(',').Append(kv.Value.Crits).Append(']');
			}
			_dmg.Clear();
			Ev("dmg", ("d", sb.Append(']').ToString()));
		}

		private static int _profWindows;
		/// <summary>The /levyprof profiler finished a window while this recording runs: the numbers go in as a prof event (and the file says it was profiled).</summary>
		public static void NoteProf(double fps, double ups, double updMs, double npcMs, double projMs, double drawMs, double aiMs, double gearMs, string levyTop, double winSecs = 0)
		{
			if (!On || _w == null) return;
			_profWindows++;
			Ev("prof", ("fps", FightRecFormat.N(fps)), ("ups", FightRecFormat.N(ups)), ("upd", FightRecFormat.N(updMs)), ("npc", FightRecFormat.N(npcMs)), ("proj", FightRecFormat.N(projMs)), ("draw", FightRecFormat.N(drawMs)), ("ai", FightRecFormat.N(aiMs)), ("gear", FightRecFormat.N(gearMs)), ("top", FightRecFormat.Esc(levyTop ?? "")), ("win", FightRecFormat.N(winSecs)));
		}

		internal static string ModList(out string gameMode)
		{
			var sb = new StringBuilder("[");
			bool first = true;
			foreach (Mod m in ModLoader.Mods)
			{
				if (m.Name == "ModLoader") continue;
				if (!first) sb.Append(','); first = false;
				sb.Append('[').Append(FightRecFormat.Esc(m.Name)).Append(',').Append(FightRecFormat.Esc(m.Version?.ToString())).Append(']');
			}
			sb.Append(']');
			gameMode = Main.GameMode switch { 0 => "Classic", 1 => "Expert", 2 => "Master", 3 => "Journey", _ => "Mode" + Main.GameMode };
			if (ModLoader.TryGetMod("CalamityMod", out Mod cal))
			{
				try
				{
					bool rev = cal.Call("GetDifficultyActive", "revengeance") is true, death = cal.Call("GetDifficultyActive", "death") is true;
					if (death) gameMode += "+Death"; else if (rev) gameMode += "+Revengeance";
				}
				catch { gameMode += "+CalamityUnknown"; }
			}
			return sb.ToString();
		}

		/// <summary>Starts a recording of <paramref name="cmd"/>. Returns the path, or null with a reason.</summary>
		public static string Start(Player cmd, string name, out string error, Dictionary<string, string> meta = null, string fileBase = null)
		{
			error = null;
			if (On) { error = "already recording to " + _path; return null; }
			try
			{
				string dir = Dir(out string dirWarn);
				if (dir == null) { error = dirWarn ?? "no recording folder"; return null; }
				_auto = AutoKind; AutoKind = 0; string extra = HeaderExtra; HeaderExtra = "";
				_gzip = GzipOverride ?? (!Headless && OutDirOverride == null);
				_startWall = DateTime.Now; _profWindows = 0; _cmdDeaths = 0; _pDead = false; _lastDeathTick = -1; _endTick = -1; _endDead = false; _dmg.Clear(); _dmgBoss = _dmgAll = 0; _lastDmgFlush = 0; LastResult = null; global::Levy.Common.Boss.BossRule.ResetFightScale();
				_cmd = cmd; _lastState = null; _sampTicks = 0; _sampMax = 0; _sampN = 0; _frames = 0; _events = 0; _bossSeen = false; _bossesSeen = 0; _bossIdsSeen.Clear(); _hbDef.Clear(); _lastBossSeen = 0;
				_nonWeapons.Clear(); _items.Clear(); _npcs.Clear(); _projs.Clear(); _buffs.Clear(); _soldiers.Clear(); _pXJump.Clear();
				_meta = meta; _fileBase = fileBase; _bossGoneTick = 0; _fightSerials.Clear(); _fightTypes.Clear(); _nextFightTicks = 0; _category = StartCategory(meta); _aimWho = -1; _parts = 1; _hitQ.Clear(); _tkNone = _tkPlayer = _tkLevy = _tkSpite = 0; _lastTk = -1; _lastTl = int.MinValue; _levyHits = _levyDeaths = 0;
				_lt.Clear(); _deadNoted.Clear(); _bossTypes.Clear(); _projHit.Clear();
				_lbuf.Clear(); _lgear.Clear(); _prefixes.Clear(); _cmdGear = int.MinValue; _bt.Clear(); _bhook.Clear(); _bkilled.Clear(); _bkillOwner.Clear(); _bpend.Clear(); _bAlive = false; _outcome = "none"; _hasCover = false; _chunks = 0; _camName = null; _camId = -1; _farCells.Clear(); _farQ.Clear(); _ntSeen.Clear(); _farCentres.Clear(); _moveCells.Clear();
				_startTick = (int)Main.GameUpdateCount; _calOn = ModLoader.HasMod("CalamityMod") && global::Levy.Common.Testing.HarnessCalamityProbe.Available; _killTick = -100000;
				_startMaxSerial = 0; for (int i = 0; i < Main.maxNPCs; i++) if (Main.npc[i].active) _startMaxSerial = Math.Max(_startMaxSerial, FightRecSpawnTag.SerialOf(Main.npc[i]));
				string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
				NPC nearest = null; float bd = float.MaxValue;
				for (int i = 0; i < Main.maxNPCs; i++)
				{
					NPC n = Main.npc[i];
					if (!n.active || n.friendly || n.townNPC || n.ModNPC is SoldierNPC || !IsFightBoss(n)) continue;
					float d = Vector2.DistanceSquared(n.Center, cmd.Center);
					if (d < bd) { bd = d; nearest = n; }
				}
				_fightBosses.Clear();
				for (int i = 0; i < Main.maxNPCs; i++)
				{
					NPC n = Main.npc[i];
					if (n.active && !n.friendly && !n.townNPC && !(n.ModNPC is SoldierNPC) && IsFightBoss(n)) NoteFightBoss(n);
				}
				bool several = _fightBosses.Count > 1; // several main bosses (the Twins): the fight is named for all of them, whichever one the caller or the nearest scan picked
				_boss = SafeName(several ? FightName(_fightBosses) : !string.IsNullOrWhiteSpace(name) ? name : (nearest == null ? null : NpcName(nearest)));
				string stem = string.IsNullOrEmpty(fileBase) ? stamp + "_" + _boss : SafeName(fileBase);
				string ext = _gzip ? FightRecFolder.Ext : ".jsonl";
				_path = System.IO.Path.Combine(dir, (_gzip ? "rec_" : "") + stem + ext);
				if (!string.IsNullOrEmpty(fileBase) || _gzip) { int dup = 2; while (File.Exists(_path) || File.Exists(_path + ".part")) _path = System.IO.Path.Combine(dir, (_gzip ? "rec_" : "") + stem + "_" + dup++ + ext); }
				long cap = _gzip ? (MaxFileBytes > 0 ? MaxFileBytes : ConfigFileBytes()) : 0;
				if (!RecWriter.TryOpen(_path, _gzip, cap, out _w, out string openWhy, _gzip ? (PartBytesOverride > 0 ? PartBytesOverride : PartBytes) : 0)) { error = "could not create " + _path + ": " + openWhy; return null; }
				_codec = _gzip ? new RowCodec() : null;
				string mods = ModList(out string mode);
				string ver = Levy.Instance?.Version?.ToString() ?? "?";
				string metaJson = FightRecFormat.MetaJson(meta);
				string hdr = ("{\"k\":\"hdr\",\"format\":" + FightRecFormat.Version + ",\"kind\":\"fight\",\"category\":" + FightRecFormat.Esc(_category) + ",\"meta\":" + metaJson + ",\"headless\":" + (Headless ? "1" : "0") + ",\"levy\":" + FightRecFormat.Esc(ver) + ",\"mods\":" + mods + ",\"mode\":" + FightRecFormat.Esc(mode)
					+ ",\"boss\":" + FightRecFormat.Esc(_boss) + ",\"player\":" + FightRecFormat.Esc(cmd.name) + ",\"startTick\":" + _startTick + ",\"hz\":" + (60 / SampleEvery)
					+ ",\"world\":" + FightRecFormat.Esc(Main.worldName) + ",\"date\":" + FightRecFormat.Esc(DateTime.Now.ToString("s"))
					+ ",\"stateNames\":" + FightRecFormat.Esc(string.Join(",", Enum.GetNames(typeof(SoldierState))))
					+ ",\"schemaP\":" + FightRecFormat.Esc(FightRecFormat.SchemaP) + ",\"flagsP\":" + FightRecFormat.Esc(FightRecFormat.SchemaPFlags)
					+ ",\"schemaB\":" + FightRecFormat.Esc(FightRecFormat.SchemaB) + ",\"schemaJ\":" + FightRecFormat.Esc(FightRecFormat.SchemaJ) + ",\"schemaC\":" + FightRecFormat.Esc(FightRecFormat.SchemaC) + ",\"schemaM\":" + FightRecFormat.Esc(FightRecFormat.SchemaM) + ",\"schemaZ\":" + FightRecFormat.Esc(FightRecFormat.SchemaZ) + ",\"codec\":" + (_gzip ? "1" : "0")
					+ ",\"tkinds\":" + FightRecFormat.Esc(FightRecFormat.TKinds) + ",\"schemaA\":" + FightRecFormat.Esc(FightRecFormat.SchemaA) + ",\"schemaL\":" + FightRecFormat.Esc(FightRecFormat.SchemaL) + ",\"flagsL\":" + FightRecFormat.Esc(FightRecFormat.SchemaLFlags)
					+ ",\"imp\":" + FightRecFormat.Esc(FightRecFormat.ImpNames) + ",\"auto\":" + _auto + ",\"gzip\":" + (_gzip ? "1" : "0") + ",\"cmd\":" + CommanderSummary(cmd) + ",\"army\":" + ArmySummary() + extra + "}");
				LastHeader = hdr;
				_w.WriteLine(hdr, true);
				WriteArena(cmd);
				Array.Clear(_accLast); _accLast[0] = int.MinValue; // force the first accessory event
				_pJump = cmd.jump; _pAnim = cmd.itemAnimation; _pDashDelay = cmd.dashDelay; _pFly = false; _pHookOut = false; _pHookAtt = false;
				On = true;
				if (_auto != 0 && !Headless) global::Levy.Common.Util.ClientProf.AutoStart();
				return _path;
			}
			catch (Exception e) { error = e.Message; Abort(); return null; }
		}

		private static void Abort()
		{
			On = false;
			try { _w?.Close(null, null, true, 3000); } catch { }
			_w = null; _cmd = null;
		}

		/// <summary>How long after the commander falls a boss that leaves still counts as having left because of it: bosses go once no player is alive, and they may still be on their way out after she has respawned (Death and Master respawn timers run to 15 s and more).</summary>
		public const int LostWindowTicks = FightRecFormat.LostWindowTicks;

		/// <summary>
		/// The result word of a fight (file name, end.result, report). won: the last boss was killed. A boss that leaves alive is lost when the commander's fall is why (she was dead when it went, or had fallen within
		/// <see cref="LostWindowTicks"/> before: a boss with no living player to target despawns, so a death reads as the boss leaving), fled when she was alive and well: dawn, distance, a timer. What the army was doing does not matter, only the commander.
		/// No boss end at all (the 20 minute limit, the recorder stopped): lost when the commander fell and a boss was seen, else ended.
		/// </summary>
		internal static string DecideResult(string outcome, int cmdDeaths, bool cmdDeadAtEnd, int endTick, int lastDeathTick, int bossesSeen) => FightRecFormat.DecideResult(outcome, cmdDeaths, cmdDeadAtEnd, endTick, lastDeathTick, bossesSeen);

		/// <summary>The word in the file name: won (boss killed), lost (the commander fell and the boss left because of it), fled (it left with the commander alive), ended (no boss, or the limit), interrupted (the world closed).</summary>
		private static string ResultWord(string reason)
		{
			if (reason == "world unloaded" || reason == "unloaded") return "interrupted";
			return DecideResult(_outcome, _cmdDeaths, _endDead, _endTick, _lastDeathTick, _bossesSeen);
		}

		/// <summary>What the file is named for: the first boss seen, else the label the automatic recorder gave the fight (an invasion, "Fight").</summary>
		private static string FileLabel() => _category == "pvp" ? "PvP" : _bossNameSeen ?? (_boss != "none" ? _boss : FightLabel ?? "Fight");
		/// <summary>Set by the automatic recorder for a fight with no boss.</summary>
		public static string FightLabel;

		public static string Stop(string reason)
		{
			if (!On) return null;
			if (_auto != 0 && !Headless) global::Levy.Common.Util.ClientProf.AutoEnding(reason == "world unloaded" || reason == "unloaded"); // closes the last profiler window while the recording still takes it
			On = false;
			if (Headless) FightRecAuto.Stopped(); else FightRecAuto.RecorderStopped(reason);
			string final = _path; var w = _w;
			bool sync = Headless || ForceSync || reason == "world unloaded" || reason == "unloaded";
			bool discard = false; string result = "ended";
			try
			{
				FlushHits(true);
				FlushBossEnd(true);
				FlushDmg(Elapsed, true);
				result = ResultWord(reason);
				discard = (Headless && _frames < 90) || (_auto != 0 && Elapsed < MinKeepTicks && _bossesSeen == 0);
				w.WriteLine("{\"k\":\"names\",\"items\":" + Names(_items) + ",\"npcs\":" + Names(_npcs) + ",\"projectiles\":" + Names(_projs) + ",\"buffs\":" + Names(_buffs) + ",\"soldiers\":" + Names(_soldiers) + ",\"prefixes\":" + Names(_prefixes) + ",\"nonweapons\":[" + string.Join(",", _nonWeapons) + "]}", true);
				int alive = 0, total = 0; for (int i = 0; i < Main.maxNPCs; i++) if (Main.npc[i].active && Main.npc[i].ModNPC is SoldierNPC) alive++;
				if (RosterSystem.Instance != null) foreach (var r in RosterSystem.Instance.Regulars) if (!r.Reserve) total++;
				double secs = Elapsed / 60.0;
				w.WriteLine("{\"k\":\"end\",\"reason\":" + FightRecFormat.Esc(reason) + ",\"ticks\":" + Elapsed + ",\"frames\":" + _frames + ",\"events\":" + _events
					+ ",\"target\":{\"none\":" + _tkNone + ",\"player\":" + _tkPlayer + ",\"levy\":" + _tkLevy + ",\"spite\":" + _tkSpite + "},\"levyHits\":" + _levyHits + ",\"levyDeaths\":" + _levyDeaths + ",\"outcome\":" + FightRecFormat.Esc(_outcome) + ",\"arenaChunks\":" + _chunks
					+ ",\"result\":" + FightRecFormat.Esc(result) + ",\"category\":" + FightRecFormat.Esc(EndCategory()) + ",\"durationSec\":" + FightRecFormat.N(secs) + ",\"bossName\":" + FightRecFormat.Esc(_bossNameSeen ?? _boss) + ",\"bosses\":" + _bossesSeen + ",\"cmdDeaths\":" + _cmdDeaths
					+ ",\"armyAlive\":" + alive + ",\"armyTotal\":" + total + ",\"hpScalePct\":" + global::Levy.Common.Boss.BossRule.FightScalePct + ",\"hpScaleSoldiers\":" + global::Levy.Common.Boss.BossRule.FightScaleSoldiers + ",\"hpScaleStrength\":" + FightRecFormat.N(global::Levy.Common.Boss.BossRule.FightScaleStrength100 / 100.0) + ",\"dmgBoss\":" + _dmgBoss + ",\"dmgAll\":" + _dmgAll + ",\"sampleUs\":" + FightRecFormat.N(SampleMeanUs) + ",\"sampleMaxUs\":" + FightRecFormat.N(SampleMaxUs) + ",\"profiled\":" + (_profWindows > 0 ? "1" : "0") + ",\"dropped\":" + w.Dropped + ",\"capped\":" + (w.Full ? "1" : "0") + ",\"writeError\":" + FightRecFormat.Esc(w.Error) + "}", true);
				_w = null;
				if (!_gzip)
				{
					w.Close(null, null, true);
					if (Headless && _frames < 90) { File.Delete(_path); Levy.Instance?.Logger.Info("[FightRec] discarded a " + _frames + "-sample recording (" + reason + ")"); _path = null; _cmd = null; _bossNameSeen = null; return null; }
					if (Headless) Levy.Instance?.Logger.Info("[FightRec] saved " + _path + " (" + reason + ", " + _frames + " samples, levy hits " + _levyHits + ", deaths " + _levyDeaths + ", target none/player/levy " + _tkNone + "/" + _tkPlayer + "/" + _tkLevy + ")");
					// the boss may have appeared after the start: rename once to carry its name
					if (_boss == "none" && _bossNameSeen != null && string.IsNullOrEmpty(_fileBase))
					{
						string np = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(_path), System.IO.Path.GetFileName(_path).Replace("_none.jsonl", "_" + SafeName(_bossNameSeen) + ".jsonl"));
						if (np != _path && !File.Exists(np)) { File.Move(_path, np); final = np; }
					}
				}
				else
				{
					string dir = System.IO.Path.GetDirectoryName(_path);
					string to = discard ? null : FightRecFolder.FileName(dir, _startWall, FileLabel(), result);
					long folderCap = MaxFolderBytes > 0 ? MaxFolderBytes : ConfigFolderBytes();
					int frames = _frames; string why = reason;
					// the post-fight report: a boss fight of a player's own game (a dedicated test server only when the self-check asks), never a world closing
					bool report = !discard && !Headless && _bossesSeen > 0 && reason != "world unloaded" && reason != "unloaded" && (!Main.dedServ || FightRecPost.TestForce);
					bool chat = report && FightRecPost.SummaryOn();
					w.Close(to, done => Finished(w, done, discard, dir, folderCap, why, frames, report, chat), sync);
					final = discard ? null : to;
				}
			}
			catch (Exception e) { Levy.Instance?.Logger.Warn("[FightRec] stop failed: " + e.Message); }
			LastResult = final;
			_path = final; _cmd = null; _bossNameSeen = null; FightLabel = null;
			if (final != null && !Main.dedServ && !Headless && reason != "stopped by command" && reason != "world unloaded" && reason != "unloaded") Main.NewText("Fight recording saved: " + System.IO.Path.GetFileName(final), 160, 255, 160);
			return final;
		}

		/// <summary>Runs on the writer thread once the file is closed and renamed: drops a too-short file, trims the folder to its cap, and reports a write problem to chat.</summary>
		private static void Finished(RecWriter w, string path, bool discard, string dir, long folderCap, string reason, int frames, bool report = false, bool chat = false)
		{
			try
			{
				if (path == null) { FightRecAuto.Post("Fight recording could not be saved: " + (w.Error ?? "unknown error") + ".", true); return; }
				if (discard) { try { File.Delete(path); } catch { } Levy.Instance?.Logger.Info("[FightRec] discarded a " + frames + "-sample recording (" + reason + ")"); return; }
				int gone = FightRecFolder.Enforce(dir, folderCap, path, out long total);
				Levy.Instance?.Logger.Info("[FightRec] saved " + path + " (" + reason + ", " + frames + " samples, " + (w.FileBytes / 1024) + " KB on disk from " + (w.RawBytes / 1024) + " KB, folder " + (total / 1048576) + " MB, " + gone + " old removed" + (w.Dropped > 0 ? ", " + w.Dropped + " lines dropped" : "") + ")");
				if (w.Error != null) FightRecAuto.Post("Fight recording hit a write error (" + w.Error + "). The file may be cut short.", true);
				if (gone > 0) FightRecAuto.Post("Removed " + gone + " old recording" + (gone == 1 ? "" : "s") + " to keep the folder under " + (folderCap / 1048576) + " MB.", false);
				if (report && w.Error == null) FightRecPost.Begin(path, dir, chat);
			}
			catch (Exception e) { Levy.Instance?.Logger.Warn("[FightRec] finishing failed: " + e.Message); }
		}
		private static string _bossNameSeen;

		private static void Line(string s) { _w.WriteLine(s); }

		/// <summary>The current part passed the part size: the next lines go to NAME_partN.levyrec, which starts with the header (plus its part number) and full rows.</summary>
		private static void NextPart()
		{
			_parts++;
			_codec?.Reset(); _hbDef.Clear();
			string h = LastHeader ?? "{\"k\":\"hdr\"}";
			_w.StartPart(h.StartsWith("{\"k\":\"hdr\",", StringComparison.Ordinal) ? "{\"k\":\"hdr\",\"part\":" + _parts + "," + h.Substring(11) : h);
			Levy.Instance?.Logger.Info("[FightRec] part " + _parts + " of " + System.IO.Path.GetFileName(_path) + " (" + (_w.FileBytes / 1024) + " KB so far)");
		}

		/// <summary>A hit on the commander waits one tick for the life it actually took (OnHurt runs before the game subtracts it, and a dodge, a heal or an immunity can undo it).</summary>
		private sealed class PendingHit { public int Tick, Dmg, Npc, Proj, Other, Life; }
		private static readonly List<PendingHit> _hitQ = new();

		/// <summary>Writes the waiting hit events with "taken": each hit's share of the life the commander lost since it (life before it minus life before the next one, or now), at most its damage.</summary>
		private static void FlushHits(bool all)
		{
			if (_hitQ.Count == 0 || _w == null) return;
			int el = Elapsed;
			if (!all && _hitQ[_hitQ.Count - 1].Tick >= el) return;
			int now = _cmd == null ? 0 : _cmd.dead ? 0 : Math.Max(0, _cmd.statLife);
			for (int i = 0; i < _hitQ.Count; i++)
			{
				var h = _hitQ[i];
				int after = i + 1 < _hitQ.Count ? _hitQ[i + 1].Life : now;
				int taken = Math.Clamp(h.Life - after, 0, Math.Max(0, h.Dmg));
				Line(FightRecFormat.Event(h.Tick, "hit", ("dmg", h.Dmg.ToString()), ("npc", h.Npc.ToString()), ("proj", h.Proj.ToString()), ("other", h.Other.ToString()), ("life", h.Life.ToString()), ("taken", taken.ToString()))); _events++;
			}
			_hitQ.Clear();
		}
		private static void Ev(string kind, params (string, string)[] extra) { Line(FightRecFormat.Event(Elapsed, kind, extra)); _events++; }
		private static string ItemName(Item it)
		{
			if (it == null || it.IsAir) return "0";
			if (!_items.ContainsKey(it.type)) _items[it.type] = it.Name;
			return it.type.ToString();
		}

		/// <summary>Called by the system hooks when a player takes damage (ModPlayer.OnHurt).</summary>
		public static void NoteHit(Player p, int damage, int srcNpcIndex, int srcProjType, int srcOther)
		{
			if (!On || p != _cmd) return;
			try
			{
				int npcType = -1;
				if (srcNpcIndex >= 0 && srcNpcIndex < Main.maxNPCs) { npcType = Main.npc[srcNpcIndex].type; _npcs[npcType] = NpcName(Main.npc[srcNpcIndex]); }
				if (srcProjType > 0 && !_projs.ContainsKey(srcProjType)) _projs[srcProjType] = Lang.GetProjectileName(srcProjType).Value;
				_hitQ.Add(new PendingHit { Tick = Elapsed, Dmg = damage, Npc = npcType, Proj = srcProjType, Other = srcOther, Life = p.statLife });
			}
			catch { }
		}

		// ------------------------------------------------------------------------------------------ arena
		private static void WriteArena(Player p)
		{
			int cx = (int)(p.Center.X / 16f), cy = (int)(p.Center.Y / 16f);
			_startCx = cx; _startCy = cy;
			int x0 = Math.Max(0, Math.Min(Main.maxTilesX - ArenaW, cx - ArenaW / 2)), y0 = Math.Max(0, Math.Min(Main.maxTilesY - ArenaH, cy - ArenaH / 2));
			Cover(x0, y0, x0 + Math.Min(ArenaW, Main.maxTilesX), y0 + Math.Min(ArenaH, Main.maxTilesY));
			try { CoverCamera(p); } catch (Exception e) { Levy.Instance?.Logger.Warn("[FightRec] static camera terrain failed: " + e.Message); }
		}

		/// <summary>A Static Camera placed near the commander (or the boss) gives the player's own arena: capture the terrain its view shows. Falls back to the plain arena growth when there is none.</summary>
		private static void CoverCamera(Player p)
		{
			StaticCameraTE best = null; float bd = float.MaxValue;
			Vector2 boss = Vector2.Zero; bool haveBoss = false;
			for (int i = 0; i < Main.maxNPCs; i++) { NPC n = Main.npc[i]; if (n.active && !n.friendly && !n.townNPC && !(n.ModNPC is SoldierNPC) && IsFightBoss(n)) { boss = n.Center; haveBoss = true; break; } }
			foreach (var te in StaticCameraTE.All())
			{
				float d = Vector2.Distance(te.ViewCenter, p.Center);
				if (haveBoss) d = Math.Min(d, Vector2.Distance(te.ViewCenter, boss));
				if (d <= CamNearTiles * 16f && d < bd) { bd = d; best = te; }
			}
			if (best == null) return;
			float f = 2f; try { f = ObserveSystem.MaxZoom; } catch { }
			if (!(f >= 1f)) f = 2f;
			int sw = Main.dedServ ? 1920 : Math.Max(800, Main.screenWidth), sh = Main.dedServ ? 1080 : Math.Max(600, Main.screenHeight);
			int wt = Math.Min(CamMaxW, (int)Math.Ceiling(sw * f / 16f)), ht = Math.Min(CamMaxH, (int)Math.Ceiling(sh * f / 16f));
			int vx = (int)(best.ViewCenter.X / 16f), vy = (int)(best.ViewCenter.Y / 16f);
			int x0 = vx - wt / 2, y0 = vy - ht / 2;
			_camName = best.Display; _camId = best.ID;
			Line("{\"k\":\"cam\",\"id\":" + best.ID + ",\"name\":" + FightRecFormat.Esc(best.Display) + ",\"x\":" + vx + ",\"y\":" + vy + ",\"x0\":" + Math.Max(0, x0) + ",\"y0\":" + Math.Max(0, y0)
				+ ",\"w\":" + wt + ",\"h\":" + ht + ",\"zoom\":" + FightRecFormat.N(f) + "}");
			Cover(x0, y0, x0 + wt, y0 + ht);
		}

		/// <summary>Captures the tiles of [x0,x1) x [y0,y1) that are not covered yet (as non-overlapping strips) and grows the covered area to the union. Returns false when nothing was added.</summary>
		private static bool Cover(int x0, int y0, int x1, int y1)
		{
			x0 = Math.Max(0, x0); y0 = Math.Max(0, y0); x1 = Math.Min(Main.maxTilesX, x1); y1 = Math.Min(Main.maxTilesY, y1);
			if (x1 <= x0 || y1 <= y0) return false;
			if (!_hasCover)
			{
				EmitChunk(x0, y0, x1, y1);
				_cx0 = x0; _cy0 = y0; _cx1 = x1; _cy1 = y1; _hasCover = true; _coverTiles = (x1 - x0) * (y1 - y0);
				return true;
			}
			if (x0 >= _cx0 && y0 >= _cy0 && x1 <= _cx1 && y1 <= _cy1) return false;
			int vx0 = Math.Min(_cx0, x0), vy0 = Math.Min(_cy0, y0), vx1 = Math.Max(_cx1, x1), vy1 = Math.Max(_cy1, y1);
			if (vx1 - vx0 > MaxCoverW || vy1 - vy0 > MaxCoverH || (long)(vx1 - vx0) * (vy1 - vy0) > MaxCoverTiles) return false;
			EmitChunk(vx0, vy0, _cx0, vy1);      // left of the old area, full height
			EmitChunk(_cx1, vy0, vx1, vy1);      // right
			EmitChunk(_cx0, vy0, _cx1, _cy0);    // above
			EmitChunk(_cx0, _cy1, _cx1, vy1);    // below
			_cx0 = vx0; _cy0 = vy0; _cx1 = vx1; _cy1 = vy1; _coverTiles = (vx1 - vx0) * (vy1 - vy0);
			return true;
		}

		private static void EmitChunk(int x0, int y0, int x1, int y1)
		{
			int w = x1 - x0, h = y1 - y0;
			if (w <= 0 || h <= 0) return;
			var rows = new List<int[]>(h); var codes = new int[w];
			for (int y = 0; y < h; y++)
			{
				for (int x = 0; x < w; x++)
				{
					Tile t = Framing.GetTileSafely(x0 + x, y0 + y);
					int c = 0;
					if (t.HasUnactuatedTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType]) c = 1;
					else if (t.HasUnactuatedTile && Main.tileSolidTop[t.TileType]) c = 2;
					else if (t.LiquidAmount > 100) c = 3;
					codes[x] = c;
				}
				rows.Add(FightRecFormat.RleEncode(codes).ToArray());
			}
			Line(FightRecFormat.Arena(x0, y0, w, h, rows));
			_chunks++;
		}

		private static void SeeEntity(float px, float py)
		{
			int tx = (int)(px / 16f), ty = (int)(py / 16f);
			if (Math.Abs(tx - _startCx) > EntityReachX || Math.Abs(ty - _startCy) > EntityReachY) return;
			if (tx < _ex0) _ex0 = tx; if (tx > _ex1) _ex1 = tx; if (ty < _ey0) _ey0 = ty; if (ty > _ey1) _ey1 = ty;
		}

		private static int FloorStep(int v) => (int)Math.Floor(v / (double)GrowStep) * GrowStep;
		private static int CeilStep(int v) => (int)Math.Ceiling(v / (double)GrowStep) * GrowStep;

		/// <summary>After each sample: when the commander, a boss part or a levy went outside the captured terrain (plus a margin), capture the missing tiles.</summary>
		private static void GrowTerrain()
		{
			if (!_hasCover || _ex1 < _ex0) return;
			int m = GrowMargin;
			if (_ex0 - m >= _cx0 && _ex1 + m < _cx1 && _ey0 - m >= _cy0 && _ey1 + m < _cy1) return;
			Cover(FloorStep(_ex0 - m), FloorStep(_ey0 - m), CeilStep(_ex1 + m + 1), CeilStep(_ey1 + m + 1));
		}

		// ---- format 12: terrain around levies far from the fight, and a name / importance line per enemy type
		public const int FarCellW = 50, FarCellH = 40, FarX = 60, FarY = 40, FarCellsPerSample = 4, MoveX = 100, MoveY = 60;
		private static readonly HashSet<long> _farCells = new(), _farCentres = new(), _moveCells = new();
		private static readonly Queue<long> _farQ = new();
		private static readonly List<(float x, float y, bool far)> _anch = new();
		private static readonly HashSet<int> _ntSeen = new();

		/// <summary>A levy outside the recorded area: queue the grid cells around it that the covered area does not hold yet (arena records with far = 1; the viewer leaves them out of the first fit).</summary>
		private static void WantFarTerrain(float px, float py, int rx = FarX, int ry = FarY, bool far = true)
		{
			int tx = (int)(px / 16f), ty = (int)(py / 16f);
			if (_hasCover && tx - GrowMargin >= _cx0 && tx + GrowMargin < _cx1 && ty - GrowMargin >= _cy0 && ty + GrowMargin < _cy1) return; // inside the captured area (it grows to hold what is near)
			// a centre cell whose window was queued already (with at least this reach) needs no work
			long ck = ((long)(tx / FarCellW) << 34) ^ ((long)(ty / FarCellH) << 4) ^ (far ? 1 : 0);
			if (!_farCentres.Add(ck)) return;
			int cx0 = Math.Max(0, (tx - rx) / FarCellW), cx1 = Math.Min((Main.maxTilesX - 1) / FarCellW, (tx + rx) / FarCellW);
			int cy0 = Math.Max(0, (ty - ry) / FarCellH), cy1 = Math.Min((Main.maxTilesY - 1) / FarCellH, (ty + ry) / FarCellH);
			for (int cx = cx0; cx <= cx1; cx++)
				for (int cy = cy0; cy <= cy1; cy++)
				{
					int x0 = cx * FarCellW, y0 = cy * FarCellH;
					if (_hasCover && x0 >= _cx0 && x0 + FarCellW <= _cx1 && y0 >= _cy0 && y0 + FarCellH <= _cy1) continue;
					long k = ((long)cx << 32) | (uint)cy; if (_farCells.Add(k)) { _farQ.Enqueue(k); if (!far) _moveCells.Add(k); }
				}
		}

		private static void PumpFarTerrain()
		{
			for (int n = 0; n < FarCellsPerSample && _farQ.Count > 0; n++)
			{
				long k = _farQ.Dequeue(); int cx = (int)(k >> 32), cy = (int)(k & 0xffffffff);
				int x0 = cx * FarCellW, y0 = cy * FarCellH, x1 = Math.Min(Main.maxTilesX, x0 + FarCellW), y1 = Math.Min(Main.maxTilesY, y0 + FarCellH);
				string a = EventRecorder.TerrainChunk(x0, y0, x1, y1);
				Line(a.Substring(0, a.Length - 1) + (_moveCells.Remove(k) ? ",\"moved\":1}" : ",\"far\":1}")); _chunks++;
			}
		}

		/// <summary>The first time a hostile type is seen: its name and importance (0 normal, 1 miniboss, 2 boss) as an nt line, so the viewer can label it before the names table at the end.</summary>
		private static void NoteType(NPC n)
		{
			if (!_ntSeen.Add(n.type)) return;
			Line("{\"k\":\"nt\",\"type\":" + n.type + ",\"name\":" + FightRecFormat.Esc(NpcName(n)) + ",\"imp\":" + EventRecorder.BaseImportance(n) + "}");
		}

		// ------------------------------------------------------------------------------------------ sampling
		private static bool Grounded(Entity e) => Math.Abs(e.velocity.Y) < 0.01f;

		/// <summary>One call per game tick while recording. Samples on every SampleEvery-th tick.</summary>
		/// <summary>Cost of the recorder's own sampling this recording: total Stopwatch ticks and count of Sample calls, and the worst one (written to the end record as sampleUs / sampleMaxUs).</summary>
		private static long _sampTicks, _sampMax; private static int _sampN;
		internal static double SampleMeanUs => _sampN == 0 ? 0 : _sampTicks * 1e6 / System.Diagnostics.Stopwatch.Frequency / _sampN;
		internal static double SampleMaxUs => _sampMax * 1e6 / System.Diagnostics.Stopwatch.Frequency;
		/// <summary>Format 15 p flag 16384: the Avatar of Emptiness's dimension is up (Wrath of the Gods; false without it).</summary>
		private static bool InRift()
		{
			try { return global::Levy.Common.Compat.Wotg.AvatarFight.Void; } catch (Exception) { return false; }
		}

		/// <summary>Format 15 event bstate (s = the state name, npc = its type): the main boss's CurrentState, for a ModNPC that has a public CurrentState property (Nameless Deity and the Avatar of Emptiness name their attack in it). Checked every 6 ticks; written on a change.</summary>
		private static readonly Dictionary<int, System.Reflection.PropertyInfo> _stateProp = new(); private static string _lastState;
		private static void NoteBossState(NPC n)
		{
			if (n.ModNPC == null) return;
			if (!_stateProp.TryGetValue(n.type, out var pi))
			{
				try { pi = n.ModNPC.GetType().GetProperty("CurrentState", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance); if (pi != null && pi.GetIndexParameters().Length != 0) pi = null; } catch (Exception) { pi = null; }
				_stateProp[n.type] = pi;
			}
			if (pi == null) return;
			string st; try { st = pi.GetValue(n.ModNPC)?.ToString(); } catch (Exception) { return; }
			if (st == null || st == _lastState) return;
			_lastState = st; Ev("bstate", ("s", FightRecFormat.Esc(st)), ("npc", n.type.ToString()));
		}

		public static void Tick()
		{
			if (!On) return;
			try
			{
				if (_cmd == null || (!_cmd.active && !IgnoreInactive && !Headless)) { Stop("player gone"); return; }
				int el = Elapsed;
				FlushHits(false);
				PollLevies(el);
				PollBosses(el);
				if (_w != null && _w.Error != null) { Stop("write error"); return; }
				if (_w != null && _w.Full) { Stop("size limit"); return; }
				if (_w != null && _w.PartDue) NextPart();
				FlushDmg(el, false);
				if (_auto != 0 ? el >= AutoMaxTicks : el >= MaxTicks) { Stop(_auto != 0 ? "20 minute limit" : "10 minute limit"); return; }
				if (el % SampleEvery != 0) return;
				long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
				Sample(el);
				long dt = System.Diagnostics.Stopwatch.GetTimestamp() - t0;
				_sampTicks += dt; _sampN++; if (dt > _sampMax) _sampMax = dt;
			}
			catch (Exception e) { Levy.Instance?.Logger.Warn("[FightRec] sample failed, stopping: " + e); Stop("error: " + e.Message); }
		}

		private static void Sample(int el)
		{
			Player p = _cmd;
			var f = new RecFrame { T = el };
			_ex0 = _ey0 = int.MaxValue; _ex1 = _ey1 = int.MinValue; SeeEntity(p.Center.X, p.Center.Y);
			// format 12: wherever the commander goes (a fight that travels 1400 tiles), the terrain around her is captured in cells once the area the recording started from cannot grow that far
			_anch.Clear(); _anch.Add((p.Center.X, p.Center.Y, false));
			bool grounded = Grounded(p) || p.sliding;
			// hook
			bool hookOut = false, hookAtt = false; Vector2 hookPos = Vector2.Zero;
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile pr = Main.projectile[i];
				if (!pr.active || pr.owner != p.whoAmI || pr.aiStyle != 7) continue;
				hookOut = true; if (pr.ai[0] == 2f) { hookAtt = true; hookPos = pr.Center; }
			}
			bool flyKit = (p.wingsLogic > 0 && p.wingTime > 0) || (p.rocketBoots > 0 && p.rocketTime > 0);
			bool fly = !grounded && p.controlJump && flyKit && p.jump == 0;
			bool dashing = p.dashDelay < 0 || p.timeSinceLastDashStarted < 8;
			int flags = (grounded ? 1 : 0) | (fly ? 2 : 0) | (hookOut ? 4 : 0) | (hookAtt ? 8 : 0) | (p.controlLeft ? 16 : 0) | (p.controlRight ? 32 : 0) | (p.controlJump ? 64 : 0)
				| (p.controlDown ? 128 : 0) | (p.controlUp ? 256 : 0) | (p.controlHook ? 512 : 0) | (p.controlUseItem ? 1024 : 0) | (dashing ? 2048 : 0) | (p.mount.Active ? 4096 : 0) | (p.dead ? 8192 : 0) | (InRift() ? 16384 : 0);
			Item held = p.HeldItem;
			f.P = new double[] { p.Center.X, p.Center.Y, p.velocity.X, p.velocity.Y, p.direction, flags, p.statLife, p.statMana, p.immuneTime, p.wingTime, p.rocketTime,
				held != null && !held.IsAir ? held.type : 0, p.mount.Active ? p.mount.Type : -1, hookPos.X, hookPos.Y, p.dashDelay };
			if (held != null && !held.IsAir && !_items.ContainsKey(held.type)) _items[held.type] = held.Name;
			if (p.dead && !_pDead)
			{
				_cmdDeaths++; _lastDeathTick = Elapsed;
				if (Elapsed - _killTick <= 120)
					Ev("cdeath", ("x", FightRecFormat.N(p.Center.X)), ("y", FightRecFormat.N(p.Center.Y)), ("n", _cmdDeaths.ToString()), ("kn", _kn.ToString()), ("kp", _kp.ToString()), ("ko", _ko.ToString()), ("kc", FightRecFormat.Esc(_kc ?? "")), ("kd", _kd.ToString()));
				else Ev("cdeath", ("x", FightRecFormat.N(p.Center.X)), ("y", FightRecFormat.N(p.Center.Y)), ("n", _cmdDeaths.ToString()));
				_killTick = -100000;
			}
			_pDead = p.dead;

			// events
			if (p.jump > 0 && _pJump == 0) Ev("jump", ("x", FightRecFormat.N(p.Center.X)), ("y", FightRecFormat.N(p.Center.Y)));
			_pJump = p.jump;
			ExtraJumpEvents(p);
			if (fly != _pFly) Ev("fly", ("on", fly ? "1" : "0"), ("wing", p.wings.ToString()), ("wt", FightRecFormat.N(p.wingTime)), ("rocket", p.rocketBoots.ToString()));
			_pFly = fly;
			bool dashStart = (_pDashDelay >= 0 && p.dashDelay < 0) || p.timeSinceLastDashStarted < _pTimeDash;
			if (dashStart) Ev("dash", ("type", p.dash.ToString()), ("dashType", p.dashType.ToString()), ("dir", p.direction.ToString()), ("vx", FightRecFormat.N(p.velocity.X)));
			_pDashDelay = p.dashDelay; _pTimeDash = p.timeSinceLastDashStarted;
			if (hookOut && !_pHookOut) Ev("hook", ("phase", "\"launch\""));
			if (hookAtt && !_pHookAtt) Ev("hook", ("phase", "\"attach\""), ("x", FightRecFormat.N(hookPos.X)), ("y", FightRecFormat.N(hookPos.Y)));
			if (!hookOut && _pHookOut) Ev("hook", ("phase", "\"release\""));
			_pHookOut = hookOut; _pHookAtt = hookAtt;
			if (p.itemAnimation > _pAnim && held != null && !held.IsAir) Ev("use", ("item", ItemName(held)), ("mana", p.statMana.ToString()));
			_pAnim = p.itemAnimation;
			if (el % 60 == 0) { WriteBuffs(p, el); CommanderGear(p); StealthSample(p); }
			AccessoryEvents(p);

			// bosses and parts
			bool anyBoss = false, otherSerial = false; int aimBest = -1;
			if (Headless && _bossSeen)
			{
				// THE ENCOUNTER RULE (see _fightSerials). A boss with a newer serial that appears while a boss of this fight stands joins it. One that stands when none of the fight's bosses does is the next fight: a harness that
				// clears the arena and spawns the next trial's boss in the same step leaves no gap, so this does not wait for the grace.
				bool member = false, stranger = false;
				for (int i = 0; i < Main.maxNPCs; i++)
				{
					NPC n = Main.npc[i];
					if (!n.active || n.friendly || n.townNPC || n.ModNPC is SoldierNPC || !IsFightBoss(n)) continue;
					if (IsNewFightSerial(n)) stranger = true; else member = true;
				}
				if (stranger && !member) { Stop("next fight started"); return; }
				if (stranger)
					for (int i = 0; i < Main.maxNPCs; i++)
					{
						NPC n = Main.npc[i];
						if (!n.active || n.friendly || n.townNPC || n.ModNPC is SoldierNPC || !IsFightBoss(n) || !IsNewFightSerial(n)) continue;
						_fightSerials.Add(FightRecSpawnTag.SerialOf(n));
						Levy.Instance?.Logger.Info("[FightRec] " + NpcName(n) + " joins the fight (spawned while a boss of it stands)");
					}
			}
			else if (TypeRule && _bossSeen)
			{
				// the same rule by boss type (see _fightTypes): a boss of a new type with no boss of the fight standing is the next fight, one that stands beside a boss of the fight joins it
				bool member = false, stranger = false;
				for (int i = 0; i < Main.maxNPCs; i++)
				{
					NPC n = Main.npc[i];
					if (!n.active || n.friendly || n.townNPC || n.ModNPC is SoldierNPC || !IsFightBoss(n)) continue;
					if (IsNewFightType(n)) stranger = true; else member = true;
				}
				// the file ends on the tick AFTER the last boss of the fight is seen gone, so the boss tracking below has written that boss's death (and its kill) first
				if (stranger && !member) { if (_nextFightTicks++ >= 1) { Stop("next fight started"); return; } } else _nextFightTicks = 0;
				if (stranger && member)
					for (int i = 0; i < Main.maxNPCs; i++)
					{
						NPC n = Main.npc[i];
						if (!n.active || n.friendly || n.townNPC || n.ModNPC is SoldierNPC || !IsFightBoss(n) || !IsNewFightType(n)) continue;
						_fightTypes.Add(n.type);
						Levy.Instance?.Logger.Info("[FightRec] " + NpcName(n) + " joins the fight (appeared while a boss of it stands)");
					}
			}
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active || n.friendly || n.townNPC || n.ModNPC is SoldierNPC) continue;
				if (!IsBossOrPart(n)) continue;
				bool isBoss = IsFightBoss(n);
				if (isBoss && TypeRule && _nextFightTicks > 0 && IsNewFightType(n)) continue;   // the next fight's boss is not recorded into this file
				if (isBoss) { anyBoss = true; if (_bossSeen && (Headless ? IsNewFightSerial(n) : TypeRule && IsNewFightType(n))) otherSerial = true; else if (Headless) _fightSerials.Add(FightRecSpawnTag.SerialOf(n)); else if (TypeRule) _fightTypes.Add(n.type); }
				bool part = !isBoss;
				SeeEntity(n.Center.X, n.Center.Y);
				if (isBoss) _anch.Add((n.Center.X, n.Center.Y, false)); // and wherever the boss goes
				if (!_npcs.ContainsKey(n.type)) _npcs[n.type] = NpcName(n);
				if (isBoss && _bossIdsSeen.Add(n.whoAmI)) { _bossesSeen++; Ev("boss", ("npc", n.type.ToString()), ("name", FightRecFormat.Esc(NpcName(n))), ("id", n.whoAmI.ToString())); NoteFightBoss(n); }
				_bossTypes.Add(n.type);
				TargetOf(n, out int tk, out int tl);
				f.B.Add(new double[] { n.type, n.whoAmI, n.Center.X, n.Center.Y, n.velocity.X, n.velocity.Y, n.life, n.lifeMax, n.ai[0], n.ai[1], n.ai[2], n.ai[3], n.target, part ? 1 : 0, tk, tl, n.width, n.height, n.realLife });
				if (isBoss)
				{
					// the boss the target counts follow: the one that owns the largest life pool (pool owners only: a segment or an arm reads through its owner)
					bool owner = n.realLife < 0 || n.realLife == n.whoAmI || n.realLife >= Main.maxNPCs || !Main.npc[n.realLife].active;
					if (owner && (aimBest < 0 || AimBetter(n, Main.npc[aimBest]))) aimBest = n.whoAmI;
				}
			}
			_aimWho = aimBest;
			if (aimBest >= 0 && el % 6 == 0) NoteBossState(Main.npc[aimBest]);
			if (aimBest >= 0)
			{
				NPC an = Main.npc[aimBest];
				TargetOf(an, out int tk, out int tl);
				if (tk == 2) _tkLevy++; else if (tk == 3) _tkSpite++; else if (tk == 1) _tkPlayer++; else _tkNone++;
				if (tk != _lastTk || tl != _lastTl) { _lastTk = tk; _lastTl = tl; Ev("tgt", ("kind", tk.ToString()), ("levy", tl.ToString()), ("boss", an.whoAmI.ToString())); }
			}
			int grace = Headless ? HeadlessGraceTicks : _auto != 0 ? AutoGraceTicks : GraceTicks;
			if (anyBoss)
			{
				if ((Headless || TypeRule) && _bossGoneTick > 0)
				{
					// the boss slot filled again after a gap: a new trial (a different spawn serial) gets its own file. The same serial is the same fight (Eater of Worlds: when its head dies a body segment becomes the head a few ticks later).
					if (otherSerial) { Stop("next fight started"); return; }
					_bossGoneTick = 0;
				}
				_bossSeen = true; _lastBossSeen = el;
			}
			else if (_bossSeen)
			{
				if (_bossGoneTick == 0) _bossGoneTick = el;
				if (el - _lastBossSeen > grace && !(Headless && el - _lastBossSeen <= SpawnerHoldTicks && FightSpawnerPending())) { Stop("boss gone"); return; }
			}

			// hostile projectiles near the player, nearest first when there are too many
			int pc = 0; RecLines.SetWindow(p.Center, ProjRangePx);
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile pr = Main.projectile[i];
				if (!pr.active || !pr.hostile) continue;
				if (LineKeys && RecLines.Collect(pr, i, f.Z) && !_projs.ContainsKey(pr.type)) _projs[pr.type] = Lang.GetProjectileName(pr.type).Value; // a beam rooted far away still reaches the fight
				if (Math.Abs(pr.Center.X - p.Center.X) > ProjRangePx || Math.Abs(pr.Center.Y - p.Center.Y) > ProjRangePx) continue;
				if (!_projs.ContainsKey(pr.type)) _projs[pr.type] = Lang.GetProjectileName(pr.type).Value;
				if (pc++ >= MaxProj) break;
				f.J.Add(new double[] { pr.type, pr.Center.X, pr.Center.Y, pr.velocity.X, pr.velocity.Y, pr.damage, pr.width, pr.height, i, pr.penetrate, Expires(pr, el) });
			}

			// format 11: the commander's own projectiles (his weapons, his minions and sentries); the army's shots, owned by the same slot, are left out
			int cc = 0;
			for (int i = 0; i < Main.maxProjectiles && cc < MaxCmdProj; i++)
			{
				Projectile pr = Main.projectile[i];
				if (!IsCommanderShot(pr, p)) continue;
				if (Math.Abs(pr.Center.X - p.Center.X) > ProjRangePx || Math.Abs(pr.Center.Y - p.Center.Y) > ProjRangePx) continue;
				if (!_projs.ContainsKey(pr.type)) _projs[pr.type] = Lang.GetProjectileName(pr.type).Value;
				f.C.Add(new double[] { pr.type, pr.Center.X, pr.Center.Y, pr.velocity.X, pr.velocity.Y, pr.width, pr.height, i, ProjKind(pr), pr.damage, pr.penetrate, Expires(pr, el) });
				cc++;
			}

			// format 14: the levies' own minions and sentries (frame key m, with the levy's id and the kind), and in a summon trace their friendly shots; a viewer draws them beside the commander's c
			int mcount = 0, mcap = SummonTrace ? MaxTraceRows : MaxMinionRows;
			for (int i = 0; i < Main.maxProjectiles && mcount < mcap; i++)
			{
				Projectile pr = Main.projectile[i];
				if (!pr.active || pr.hostile) continue;
				bool mn = pr.minion || pr.sentry;
				if (!mn && !SummonTrace) continue;
				if (!pr.TryGetGlobalProjectile(out global::Levy.Common.Globals.SoldierProjectileTag mtag) || mtag.SoldierIndex < 0 || mtag.SoldierIndex >= Main.maxNPCs) continue;
				if (!mn && (!pr.friendly || pr.damage <= 0 || pr.aiStyle == 7)) continue;
				if (!(Main.npc[mtag.SoldierIndex].ModNPC is SoldierNPC owner) || !Main.npc[mtag.SoldierIndex].active) continue;
				if (Math.Abs(pr.Center.X - p.Center.X) > ProjRangePx || Math.Abs(pr.Center.Y - p.Center.Y) > ProjRangePx) continue;
				if (!_projs.ContainsKey(pr.type)) _projs[pr.type] = Lang.GetProjectileName(pr.type).Value;
				f.M.Add(new double[] { pr.type, pr.Center.X, pr.Center.Y, pr.velocity.X, pr.velocity.Y, pr.width, pr.height, i, LevyId(owner, mtag.SoldierIndex), ProjKind(pr), pr.damage, pr.penetrate, Expires(pr, el) });
				mcount++;
			}

			// levies
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active || !(n.ModNPC is SoldierNPC s)) continue;
				// format 12: every levy is recorded wherever it stands; one outside the captured terrain gets terrain cells of its own
				if (Math.Abs(n.Center.X - p.Center.X) > LevyRangePx || Math.Abs(n.Center.Y - p.Center.Y) > LevyRangePx) _anch.Add((n.Center.X, n.Center.Y, true));
				int id = LevyId(s, n.whoAmI);
				if (s.Record != null && !_soldiers.ContainsKey(id)) _soldiers[id] = s.Record.Name;
				SeeEntity(n.Center.X, n.Center.Y);
				if (el % 30 == 0) LevyBuffs(n, id, el);
				if (el % 60 == 0) LevyGear(s, id);
				Item lh = s.Dummy?.HeldItem;
				int lflags = (Grounded(n) ? 1 : 0) | (s.IsFlying ? 2 : 0) | (s.IsAerial ? 4 : 0) | (s.IsHooking ? 8 : 0) | (s.MoveBlocked ? 16 : 0);
				if (lh != null && !lh.IsAir && !_items.ContainsKey(lh.type)) _items[lh.type] = lh.Name;
				f.L.Add(new double[] { id, n.Center.X, n.Center.Y, n.velocity.X, n.velocity.Y, lflags, n.life, s.OfficerEngaged ? (int)SoldierState.Engage : (int)s.State, lh != null && !lh.IsAir ? lh.type : 0, s.WingTime, n.lifeMax, n.width, n.height });
			}
			// hostile adds and minions that are not boss parts (creepers, servants, worms, bees, slimes ...)
			int ac = 0;
			for (int i = 0; i < Main.maxNPCs && ac < MaxAdds; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active || n.friendly || n.townNPC || n.ModNPC is SoldierNPC || n.damage <= 0 || n.lifeMax <= 1 || n.dontCountMe) continue;
				if (Math.Abs(n.Center.X - p.Center.X) > AddRangePx || Math.Abs(n.Center.Y - p.Center.Y) > AddRangePx) continue;
				if (IsBossOrPart(n)) continue;
				if (!_npcs.ContainsKey(n.type)) _npcs[n.type] = NpcName(n);
				NoteType(n);
				TargetOf(n, out int atk, out int atl);
				SeeEntity(n.Center.X, n.Center.Y);
				f.A.Add(new double[] { n.type, n.whoAmI, n.Center.X, n.Center.Y, n.velocity.X, n.velocity.Y, n.life, n.lifeMax, atk, atl, n.width, n.height });
				_inA.Add(n.whoAmI);
				ac++;
			}
			// format 7: the hitbox of every other hostile NPC in range that b and a do not carry: worm segments of the adds (Perforator, Desert Nuisance, Devourer ...), damage-0 adds, boss helpers
			int hc = 0;
			for (int i = 0; i < Main.maxNPCs && hc < MaxHitboxes; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active || n.friendly || n.townNPC || n.ModNPC is SoldierNPC || n.type <= 0 || _inA.Contains(i)) continue;
				if (Math.Abs(n.Center.X - p.Center.X) > AddRangePx || Math.Abs(n.Center.Y - p.Center.Y) > AddRangePx) continue;
				if (IsBossOrPart(n)) continue;
				int fl = (n.damage > 0 ? 1 : 0) | (n.dontTakeDamage ? 2 : 0) | (n.realLife >= 0 && n.realLife != n.whoAmI ? 4 : 0);
				int rl = n.realLife >= 0 && n.realLife != n.whoAmI ? n.realLife : -1;
				long def = ((((long)n.type * 4099 + n.width) * 4099 + n.height) * 4099 + (rl + 1)) * 8 + fl;
				int ix = (int)Math.Round(n.Center.X), iy = (int)Math.Round(n.Center.Y);
				if (!_npcs.ContainsKey(n.type)) _npcs[n.type] = NpcName(n);
				NoteType(n);
				if (_hbDef.TryGetValue(i, out long old) && old == def) f.S.Add(new double[] { i, ix, iy });
				else { _hbDef[i] = def; f.S.Add(new double[] { n.type, i, ix, iy, n.width, n.height, rl, fl }); }
				hc++;
			}
			_inA.Clear();
			GrowTerrain();
			// after the captured area grew: what is still outside it gets cells (the commander and bosses a wide window, far levies a smaller one)
			foreach (var a in _anch) { if (a.far) WantFarTerrain(a.x, a.y); else WantFarTerrain(a.x, a.y, MoveX, MoveY, far: false); }
			PumpFarTerrain();
			Line(FightRecFormat.Frame(f, _codec));
			_frames++;
		}

		// ------------------------------------------------------------------------------------------ boss target, levy hits and deaths
		/// <summary>The id a levy goes by in a recording: its record id, or -whoAmI with no record. Officers all carry the same synthetic record id (-1) and militia have their own negative ids, so an officer is -OfficerIdBase - whoAmI.</summary>
		internal const int OfficerIdBase = 100000;
		internal static int LevyId(SoldierNPC s, int whoAmI) => s.Record == null ? -whoAmI : s.OfficerMode ? -OfficerIdBase - whoAmI : s.Record.Id;

		/// <summary>The aim boss rule: a boss that can be hurt beats one that cannot, then the larger life pool, then the boss followed so far, then the lower slot.</summary>
		private static bool AimBetter(NPC a, NPC b)
		{
			if (a.dontTakeDamage != b.dontTakeDamage) return !a.dontTakeDamage;
			if (a.lifeMax != b.lifeMax) return a.lifeMax > b.lifeMax;
			if (a.whoAmI == _aimWho) return true;
			if (b.whoAmI == _aimWho) return false;
			return a.whoAmI < b.whoAmI;
		}

		/// <summary>Levies within <see cref="ArenaRangeTiles"/> of the commander or a fight boss.</summary>
		internal static int LeviesInArena()
		{
			float r = ArenaRangeTiles * 16f; int c = 0;
			var anchors = new List<Vector2>(4);
			if (_cmd != null) anchors.Add(_cmd.Center);
			for (int i = 0; i < Main.maxNPCs; i++) { NPC n = Main.npc[i]; if (n.active && !n.friendly && !(n.ModNPC is SoldierNPC) && IsFightBoss(n) && (n.realLife < 0 || n.realLife == n.whoAmI)) anchors.Add(n.Center); }
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i]; if (!n.active || !(n.ModNPC is SoldierNPC)) continue;
				foreach (var a in anchors) if (Math.Abs(n.Center.X - a.X) <= r && Math.Abs(n.Center.Y - a.Y) <= r) { c++; break; }
			}
			return c;
		}

		/// <summary>An NPC whose target slot is the empty one (255) between AI calls still aimed at someone on its last search: NPC.targetRect holds that body's hitbox. The player or levy standing there (within 4 tiles) is its target.</summary>
		internal static void TargetFromRect(NPC n, ref int kind, ref int levyId)
		{
			var r = n.targetRect; if (r.Width <= 0 || r.Height <= 0) return;
			Vector2 c = r.Center.ToVector2(); const float near = 64f;
			for (int i = 0; i < Main.maxPlayers; i++) { Player p = Main.player[i]; if (p != null && p.active && !p.dead && Vector2.Distance(p.Center, c) <= near) { kind = 1; levyId = -1; return; } }
			for (int i = 0; i < Main.maxNPCs; i++) { NPC s = Main.npc[i]; if (s.active && s.ModNPC is SoldierNPC sn && Vector2.Distance(s.Center, c) <= near) { kind = 2; levyId = LevyId(sn, i); return; } }
		}

		/// <summary>What the boss is attacking right now: kind 0 none, 1 player, 2 levy (the targeting lock, or the boss's own NPC target; levy = its recording id, see <see cref="LevyId"/>), 3 spite (no real target on a levy, but the boss rule's grudge redirects its shots and dashes at one; levy = that one).</summary>
		internal static void TargetOf(NPC n, out int kind, out int levyId)
		{
			kind = 0; levyId = -1;
			try
			{
				var data = LevyNpcData.Of(n);
				int st = data.SoldierTarget; bool spite = false;
				if (!(st >= 0 && st < Main.maxNPCs && Main.npc[st].active && Main.npc[st].ModNPC is SoldierNPC))
				{
					st = -1;
					if (n.target >= 300 && n.target - 300 < Main.maxNPCs && Main.npc[n.target - 300].active && Main.npc[n.target - 300].ModNPC is SoldierNPC) st = n.target - 300;
					else { var sp = BossRule.SpiteTargetOf(n); if (sp != null && sp.NPC.active) { st = sp.NPC.whoAmI; spite = true; } }
				}
				if (st >= 0) { var s = (SoldierNPC)Main.npc[st].ModNPC; kind = spite ? 3 : 2; levyId = LevyId(s, st); return; }
				if (n.target >= 0 && n.target < Main.maxPlayers) kind = 1; // the stand-in commander of a headless server flips inactive, so a valid player slot counts
				else if ((n.target == SoldierNPC.DummySlot || n.target < 0) && IsBossOrPart(n)) TargetFromRect(n, ref kind, ref levyId); // bosses only: an add with slot 255 simply has no target
			}
			catch { }
		}

		/// <summary>Called from a GlobalNPC just before a hostile projectile strikes a levy, so the hit event can name the projectile.</summary>
		public static void NoteLevyProjectile(NPC levy, Projectile pr)
		{
			if (!On) return;
			_projHit[levy.whoAmI] = (Main.GameUpdateCount, pr.type);
			if (!_projs.ContainsKey(pr.type)) _projs[pr.type] = Lang.GetProjectileName(pr.type).Value;
		}

		private static bool AttackerIsBoss(SoldierNPC s)
		{
			int idx = s.LastAttackerIndex;
			if (idx >= 0 && idx < Main.maxNPCs && Main.npc[idx].active && Main.npc[idx].type == s.LastAttackerType) return IsBossOrPart(Main.npc[idx]);
			return s.LastAttackerType > 0 && _bossTypes.Contains(s.LastAttackerType);
		}

		private static void LevyHitEvent(SoldierNPC s, NPC n, int id, int dmg, int lifeAfter, bool kill)
		{
			bool proj = _projHit.TryGetValue(n.whoAmI, out var ph) && Main.GameUpdateCount - ph.tick <= 1;
			bool boss = AttackerIsBoss(s);
			bool none = s.LastAttackerType <= 0 && s.LastAttackerIndex < 0;
			string src = proj ? "proj" : none ? "other" : boss ? "body" : "minion";
			string by = none ? "world" : boss ? "boss" : "minion";
			int at = s.LastAttackerType;
			if (at > 0 && !_npcs.ContainsKey(at)) _npcs[at] = Lang.GetNPCNameValue(at);
			Ev("lhit", ("id", id.ToString()), ("dmg", dmg.ToString()), ("src", FightRecFormat.Esc(src)), ("by", FightRecFormat.Esc(by)), ("npc", at.ToString()), ("proj", (proj ? ph.proj : -1).ToString()),
				("life", Math.Max(0, lifeAfter).ToString()), ("x", FightRecFormat.N(n.Center.X)), ("y", FightRecFormat.N(n.Center.Y)), ("kill", kill ? "1" : "0"));
			_levyHits++;
		}

		/// <summary>Called from the levy's GlobalNPC.CheckDead (the lethal blow). Logs the killing hit and the death.</summary>
		public static void NoteLevyDeath(NPC n)
		{
			if (!On || !(n.ModNPC is SoldierNPC s)) return;
			try
			{
				int id = LevyId(s, n.whoAmI);
				if (!_deadNoted.Add(id)) return;
				_lt.TryGetValue(id, out var t);
				LevyHitEvent(s, n, id, t != null ? Math.Max(1, t.Life) : 1, 0, true);
				Ev("ldeath", ("id", id.ToString()), ("x", FightRecFormat.N(n.Center.X)), ("y", FightRecFormat.N(n.Center.Y)), ("npc", s.LastAttackerType.ToString()), ("by", FightRecFormat.Esc(AttackerIsBoss(s) ? "boss" : s.LastAttackerType > 0 ? "minion" : "world")));
				_levyDeaths++;
				_lt.Remove(id);
			}
			catch { }
		}

		/// <summary>Once per tick: a levy whose life dropped since the last tick was hit (the lethal blow comes through NoteLevyDeath).</summary>
		private static void PollLevies(int el)
		{
			foreach (var t in _lt.Values) t.Seen = false;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active || !(n.ModNPC is SoldierNPC s) || n.life <= 0) continue;
				int id = LevyId(s, n.whoAmI);
				if (_deadNoted.Contains(id)) continue;
				if (!_lt.TryGetValue(id, out var t)) { t = new LTrack { Life = n.life }; _lt[id] = t; }
				if (n.life < t.Life) LevyHitEvent(s, n, id, t.Life - n.life, n.life, false);
				t.Life = n.life; t.Max = n.lifeMax; t.X = n.Center.X; t.Y = n.Center.Y; t.Who = n.whoAmI; t.Seen = true;
			}
			// a tracked levy that vanished without a lethal blow was removed by the harness (cleanup, replacement); not a death
			_gone.Clear();
			foreach (var kv in _lt) if (!kv.Value.Seen) _gone.Add(kv.Key);
			foreach (int id in _gone) _lt.Remove(id);
		}

		// ------------------------------------------------------------------------------------------ boss death / despawn (format 4)
		/// <summary>GlobalNPC hook: a fight boss was struck (damage from NPC.HitEffect).</summary>
		public static void NoteBossHit(NPC n, int dmg)
		{
			n = BossRoot(n);
			if (!On || n == null) return;
			_bhook[n.whoAmI] = (Elapsed, dmg, "other", -1, "");
		}

		/// <summary>GlobalNPC hook: names what struck the boss (a player item or a projectile), called right after the hit.</summary>
		public static void NoteBossSource(NPC n, string src, int type, string name)
		{
			n = BossRoot(n);
			if (!On || n == null) return;
			if (_bhook.TryGetValue(n.whoAmI, out var h) && Elapsed - h.tick <= 1) _bhook[n.whoAmI] = (h.tick, h.dmg, src, type, name ?? "");
			else _bhook[n.whoAmI] = (Elapsed, 0, src, type, name ?? "");
		}

		/// <summary>GlobalNPC.OnKill of a fight boss: it died (as opposed to leaving).</summary>
		public static void NoteBossKill(NPC n)
		{
			if (!On) return;
			int el = Elapsed;
			NPC r = BossRoot(n);
			if (r != null) _bkilled[r.whoAmI] = el;
			// a pool of segments that share one life (realLife): the kill of any member is the kill of the owner, whichever segment the game ran the loot on
			int owner = n.realLife >= 0 && n.realLife < Main.maxNPCs ? n.realLife : n.whoAmI;
			_bkillOwner[owner] = el;
		}

		/// <summary>The fight boss a struck or killed NPC belongs to: itself, or for a worm segment the head that owns its life (realLife). Null when neither is a fight boss.
		/// A worm's final blow can land on a body segment, so hits and kills on any part count for the head.</summary>
		internal static NPC BossRoot(NPC n)
		{
			if (n == null) return null;
			if (IsFightBoss(n)) return n;
			if (n.realLife >= 0 && n.realLife < Main.maxNPCs && n.realLife != n.whoAmI) { NPC r = Main.npc[n.realLife]; if (IsFightBoss(r)) return r; }
			return null;
		}

		/// <summary>
		/// True when a boss that left the world was killed. THE KILL RULE: the game's death path ran (GlobalNPC.OnKill, i.e. NPCLoot, for the boss, any part of its realLife pool, or the head that owns a segment), or its last life was 0.
		/// An NPC that goes inactive without that is a boss that LEFT (despawn), whatever life it had: Calamity removes a boss with no live player to target, and a worm that is despawned after a blow that left it at 0.8% is not dead.
		/// (Calamity's death animation leaves life at 1 and runs the death path when it ends, so the hook is what tells a finished death from a removal.)
		/// </summary>
		internal static bool LooksKilled(int life, bool onKill) => onKill || life <= 0;

		private static bool KillHook(BTrack t)
		{
			return (_bkilled.TryGetValue(t.Slot, out int k1) && k1 >= t.Born) || (_bkillOwner.TryGetValue(t.Owner, out int k2) && k2 >= t.Born) || (_bkillOwner.TryGetValue(t.Slot, out int k3) && k3 >= t.Born);
		}

		private static void PollBosses(int el)
		{
			foreach (var t in _bt.Values) t.Seen = false;
			bool alive = false;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active || n.friendly || n.townNPC || n.ModNPC is SoldierNPC || !IsFightBoss(n)) continue;
				int serial = FightRecSpawnTag.SerialOf(n);
				if (_bt.TryGetValue(i, out var t) && (t.Type != n.type || (serial != t.Serial && serial > 0 && t.Serial > 0)))
				{
					// the slot now holds a different NPC: the old one left
					_bt.Remove(i); BossGone(t, el); _bhook.Remove(i); t = null;
				}
				if (t == null)
				{
					t = new BTrack { Slot = i, Type = n.type, Serial = serial, Life = n.life, Name = NpcName(n), Born = el };
					_bt[i] = t;
				}
				if (n.life < t.Life)
				{
					if (_bhook.TryGetValue(i, out var h) && el - h.tick <= 2) { t.HitT = h.tick; t.HitDmg = h.dmg > 0 ? h.dmg : t.Life - n.life; t.HitSrc = h.src; t.HitType = h.type; t.HitName = h.name; }
					else { t.HitT = el; t.HitDmg = t.Life - n.life; t.HitSrc = "other"; t.HitType = -1; t.HitName = ""; }
				}
				t.Life = n.life; t.Max = n.lifeMax; t.X = n.Center.X; t.Y = n.Center.Y; t.Seen = true; t.Owner = n.realLife >= 0 && n.realLife < Main.maxNPCs ? n.realLife : i;
				if (i == _aimWho && t.Max > 0 && n.life > 0) BossMilestones(t, n);
				if (!((Headless && IsNewFightSerial(n)) || (TypeRule && _bossSeen && IsFightBoss(n) && IsNewFightType(n)))) alive = true;
			}
			_bgone.Clear();
			foreach (var kv in _bt) if (!kv.Value.Seen) _bgone.Add(kv.Key);
			foreach (int id in _bgone) { var t = _bt[id]; _bt.Remove(id); BossGone(t, el); _bhook.Remove(id); }
			_bAlive = alive;
			FlushBossEnd(false);
		}

		private static readonly int[] MilestonePcts = { 75, 50, 25, 10 };
		/// <summary>The primary boss's life crossed 75, 50, 25 or 10 percent: one bph event each, with the army and the commander at that moment (what a "phase" is for a report: the boss's own phases are not readable from outside).</summary>
		private static void BossMilestones(BTrack t, NPC n)
		{
			int pct = (int)(100L * n.life / Math.Max(1, n.lifeMax));
			for (int k = 0; k < MilestonePcts.Length; k++)
			{
				int bit = 1 << k;
				if (pct <= MilestonePcts[k] && (t.Mil & bit) == 0)
				{
					t.Mil |= bit;
					Ev("bph", ("pct", MilestonePcts[k].ToString()), ("npc", n.type.ToString()), ("name", FightRecFormat.Esc(NpcName(n))), ("id", n.whoAmI.ToString()), ("army", LeviesInArena().ToString()), ("hp", (_cmd != null ? _cmd.statLife : 0).ToString()));
				}
			}
		}

		private static void BossGone(BTrack t, int el)
		{
			// killed: the game's OnKill fired for that slot or its realLife pool, or its last seen life was already 0. Nothing else: a boss that vanishes alive left.
			// the lethal blow lands after the last poll: take the hook's note, if any
			if (_bhook.TryGetValue(t.Slot, out var h) && h.tick >= t.HitT) { t.HitT = h.tick; t.HitDmg = h.dmg > 0 ? h.dmg : t.HitDmg; t.HitSrc = h.src; t.HitType = h.type; t.HitName = h.name; }
			t.Hook = KillHook(t);
			bool killed = LooksKilled(t.Life, t.Hook);
			_bpend.Add((t, killed, el));
		}

		/// <summary>Writes bdeath / bdespawn once the boss has been gone for a few ticks (a worm's head is replaced by a segment within a few ticks; that is not an end).</summary>
		private static void FlushBossEnd(bool force)
		{
			if (_bpend.Count == 0) return;
			int el = Elapsed;
			if (!force && el - _bpend[_bpend.Count - 1].tick < EndGapTicks) return;
			// the fight's last boss left while one of its summoners is still out (Anahita's LeviathanSpawner): not the fight's end yet; the boss it brings decides whether this end is final
			if (!force && !_bAlive && Headless && el - _bpend[_bpend.Count - 1].tick <= SpawnerHoldTicks && FightSpawnerPending()) return;
			if (_bAlive)
			{
				// others still stand: a different boss type that ended is an event of its own (Twins), a same-type successor is a handoff
				foreach (var p in _bpend)
				{
					bool successor = false; foreach (var o in _bt.Values) if (o.Type == p.t.Type) successor = true;
					if (!successor) WriteBossEnd(p.t, p.killed, p.tick, false);
				}
				_bpend.Clear();
				return;
			}
			var flags = new bool[_bpend.Count];
			for (int i = 0; i < flags.Length; i++) flags[i] = _bpend[i].killed;
			var last = _bpend[FinalEndIndex(flags)];
			WriteBossEnd(last.t, last.killed, last.tick, true); // earlier worm heads that died one after another are dropped; the final one is the outcome
			_bpend.Clear();
		}

		/// <summary>
		/// Which of the bosses that left in the closing window (in the order they went) names the fight's end: the last one that was KILLED, else the last one. Everything that leaves together with the kill is not a second ending:
		/// Moon Lord's hands and head vanish with the core that died (no OnKill, last life untouched), and the Lunar Pillars spawned by the Lunatic Cultist's death are purged a tick later; taking the last entry read both
		/// kills as a despawn. Worm heads that fall one after another are all kills, so the last of them still decides.
		/// </summary>
		internal static int FinalEndIndex(IReadOnlyList<bool> killed)
		{
			if (Environment.GetEnvironmentVariable("LEVY_RECEND") == "0") return Math.Max(0, killed.Count - 1); // A/B switch: the old rule, the last one to go
			for (int i = killed.Count - 1; i >= 0; i--) if (killed[i]) return i;
			return Math.Max(0, killed.Count - 1);
		}

		private static void WriteBossEnd(BTrack t, bool killed, int tick, bool final)
		{
			if (final) { _outcome = killed ? "killed" : "despawn"; _endTick = tick; _endDead = _pDead; }
			var ex = new List<(string, string)> { ("npc", t.Type.ToString()), ("name", FightRecFormat.Esc(t.Name)), ("id", t.Slot.ToString()), ("x", FightRecFormat.N(t.X)), ("y", FightRecFormat.N(t.Y)),
				("life", Math.Max(0, t.Life).ToString()), ("max", t.Max.ToString()), ("final", final ? "1" : "0"), ("kh", t.Hook ? "1" : "0") };
			if (t.HitT >= 0) { ex.Add(("ht", t.HitT.ToString())); ex.Add(("hd", t.HitDmg.ToString())); ex.Add(("hs", FightRecFormat.Esc(t.HitSrc))); ex.Add(("hy", t.HitType.ToString())); ex.Add(("hn", FightRecFormat.Esc(t.HitName ?? ""))); }
			Line(FightRecFormat.Event(tick, killed ? "bdeath" : "bdespawn", ex.ToArray())); _events++;
		}

		private static string GearItem(Item it, int slot, bool stack)
		{
			if (it == null || it.IsAir) return null;
			if (!_items.ContainsKey(it.type)) _items[it.type] = it.Name;
			if (it.prefix > 0 && !_prefixes.ContainsKey(it.prefix)) { try { _prefixes[it.prefix] = Lang.prefix[it.prefix].Value; } catch { } }
			return stack ? "[" + slot + "," + it.type + "," + it.prefix + "," + it.stack + "]" : "[" + slot + "," + it.type + "," + it.prefix + "]";
		}

		private static int GearHash(Item it, int h) => it == null || it.IsAir ? h * 31 + 7 : (h * 31 + it.type) * 31 + it.prefix * 7;

		/// <summary>The commander's equipment: armor, accessories, vanity, hotbar and ammo. Written when it changes.</summary>
		private static void CommanderGear(Player p)
		{
			int h = 17;
			for (int i = 0; i < 20; i++) h = GearHash(p.armor[i], h);
			for (int i = 0; i < 10; i++) h = GearHash(p.inventory[i], h);
			for (int i = 54; i < 58; i++) h = GearHash(p.inventory[i], h);
			if (h == _cmdGear) return;
			_cmdGear = h;
			var arm = new List<string>(); var inv = new List<string>();
			for (int i = 0; i < 20; i++) { string g = GearItem(p.armor[i], i, false); if (g != null) arm.Add(g); }
			for (int i = 0; i < 10; i++) { string g = GearItem(p.inventory[i], i, true); if (g != null) inv.Add(g); }
			for (int i = 54; i < 58; i++) { string g = GearItem(p.inventory[i], i, true); if (g != null) inv.Add(g); }
			Ev("gear", ("who", "\"cmd\""), ("arm", "[" + string.Join(",", arm) + "]"), ("inv", "[" + string.Join(",", inv) + "]"));
		}

		/// <summary>One levy's gear (weapon, sidearm, armor, accessories, ammo pouch, hook), written at first sight and when it changes.</summary>
		private static void LevyGear(SoldierNPC s, int id)
		{
			var g = s.Record?.Gear; if (g == null) return;
			int h = 17;
			h = GearHash(g.Weapon, h); h = GearHash(g.Sidearm, h); h = GearHash(g.Head, h); h = GearHash(g.Body, h); h = GearHash(g.Legs, h);
			for (int i = 0; i < g.Accessories.Length; i++) h = GearHash(g.Accessories[i], h);
			h = GearHash(g.Ammo, h); h = GearHash(g.Hook, h); h = GearHash(g.Wings, h); h = GearHash(g.Boots, h);
			if (_lgear.TryGetValue(id, out int was) && was == h) return;
			_lgear[id] = h;
			var l = new List<string>();
			void Add(Item it, int slot) { string x = GearItem(it, slot, true); if (x != null) l.Add(x); }
			Add(g.Weapon, 0); Add(g.Sidearm, 1); Add(g.Head, 2); Add(g.Body, 3); Add(g.Legs, 4);
			for (int i = 0; i < g.Accessories.Length; i++) Add(g.Accessories[i], 5 + i);
			Add(g.Ammo, 11); Add(g.Hook, 12); Add(g.Wings, 13); Add(g.Boots, 14);
			Ev("lgear", ("id", id.ToString()), ("g", "[" + string.Join(",", l) + "]"));
		}

		/// <summary>A levy's buffs, written when the set changes (checked twice a second).</summary>
		private static void LevyBuffs(NPC n, int id, int el)
		{
			var sb = new StringBuilder("["); bool first = true; string key = "";
			for (int i = 0; i < NPC.maxBuffs; i++)
			{
				if (n.buffType[i] <= 0 || n.buffTime[i] <= 0) continue;
				if (!_buffs.ContainsKey(n.buffType[i])) _buffs[n.buffType[i]] = Lang.GetBuffName(n.buffType[i]);
				if (!first) sb.Append(','); first = false;
				sb.Append('[').Append(n.buffType[i]).Append(',').Append(n.buffTime[i]).Append(']'); key += n.buffType[i] + ",";
			}
			sb.Append(']');
			_lbuf.TryGetValue(id, out string was);
			if ((was ?? "") == key) return;
			_lbuf[id] = key;
			Ev("lbuf", ("id", id.ToString()), ("b", sb.ToString()));
		}

		private static void ExtraJumpEvents(Player p)
		{
			// a stand-in player made before the mods registered their jumps (a dedicated-server test) has a state array too short for them
			int have = int.MaxValue;
			try { var f = typeof(Player).GetField("extraJumps", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public); if (f?.GetValue(p) is Array a) have = a.Length; } catch { }
			foreach (var (key, jump) in ExtraJumpList())
			{
				if (jump.Type >= have) continue;
				bool active = p.GetJumpState(jump).Active;
				_pXJump.TryGetValue(key, out bool was);
				if (active && !was) Ev("xjump", ("name", FightRecFormat.Esc(jump.Name)), ("x", FightRecFormat.N(p.Center.X)), ("y", FightRecFormat.N(p.Center.Y)));
				_pXJump[key] = active;
			}
		}

		private static List<(int, ExtraJump)> _xj;
		private static List<(int, ExtraJump)> ExtraJumpList()
		{
			if (_xj != null) return _xj;
			_xj = new List<(int, ExtraJump)>();
			var seen = new HashSet<ExtraJump>();
			void Add(ExtraJump j) { if (j != null && seen.Add(j)) _xj.Add((_xj.Count, j)); }
			try
			{
				const System.Reflection.BindingFlags bf = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
				foreach (var pi in typeof(ExtraJump).GetProperties(bf)) if (pi.PropertyType == typeof(ExtraJump) && pi.GetIndexParameters().Length == 0) Add(pi.GetValue(null) as ExtraJump);
				foreach (var fi in typeof(ExtraJumpLoader).GetFields(bf))
					if (fi.GetValue(null) is System.Collections.IEnumerable en) foreach (object o in en) if (o is ExtraJump j) Add(j);
			}
			catch (Exception e) { Levy.Instance?.Logger.Warn("[FightRec] extra jump list: " + e.Message); }
			return _xj;
		}

		private static void WriteBuffs(Player p, int el)
		{
			string b = BuffList(p, _buffs);
			if (b != null) Ev("buffs", ("b", b));
		}

		/// <summary>The player's active buffs as "[[type,time],...]" (null when none), naming each new type into <paramref name="names"/>. Walks the arrays' own length, not Player.MaxBuffs:
		/// a mod's ExtraPlayerBuffSlots raises MaxBuffs after load, and a Player built before that (a server's player slots) keeps 44.</summary>
		internal static string BuffList(Player p, Dictionary<int, string> names)
		{
			var sb = new StringBuilder("[");
			bool first = true;
			int nb = Math.Min(p.buffType.Length, p.buffTime.Length);
			for (int i = 0; i < nb; i++)
			{
				if (p.buffType[i] <= 0) continue;
				if (names != null && !names.ContainsKey(p.buffType[i])) names[p.buffType[i]] = Lang.GetBuffName(p.buffType[i]);
				if (!first) sb.Append(','); first = false;
				sb.Append('[').Append(p.buffType[i]).Append(',').Append(p.buffTime[i]).Append(']');
			}
			sb.Append(']');
			return first ? null : sb.ToString();
		}

		private static void AccessoryEvents(Player p)
		{
			bool changed = false; var cur = new int[10];
			for (int i = 0; i < 10; i++) { cur[i] = p.armor[i] != null && !p.armor[i].IsAir ? p.armor[i].type : 0; if (cur[i] != _accLast[i]) changed = true; }
			if (!changed) return;
			var sb = new StringBuilder("[");
			for (int i = 0; i < 10; i++) { if (i > 0) sb.Append(','); sb.Append(cur[i]); if (cur[i] != 0 && !_items.ContainsKey(cur[i])) _items[cur[i]] = p.armor[i].Name; }
			sb.Append(']');
			Ev("acc", ("slots", sb.ToString()));
			_accLast = cur;
		}
	}
}
