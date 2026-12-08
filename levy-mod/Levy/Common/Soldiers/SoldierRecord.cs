using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader.IO;
using Levy.Common.Config;
using Levy.Common.Flavor;
using Levy.Common.Systems;

namespace Levy.Common.Soldiers
{
	/// <summary>
	/// A soldier is a saved record plus a body. Regulars persist in world data; militia records live only while mustered.
	/// </summary>
	public class SoldierRecord
	{
		// ---- identity ----
		public int Id;
		public string Name = "Pvt. Nobody";
		public SoldierKind Kind = SoldierKind.Regular;
		public Grade Grade = Grade.Levy;
		public Temperament Temperament = Temperament.Greenhorn;
		public bool Veteran;

		// ---- growth ----
		public int LifeCrystals, LifeFruit, ManaCrystals;
		public int CurrentHp = LevyConstants.BaseHp;
		public int Mana = LevyConstants.BaseMana;
		public int Kills, BossFightsSurvived;
		/// <summary>Kills by NPC type (a boss counts by its own type). Saved by NPC name so a changed mod list cannot shift it; not sent to clients.</summary>
		public Dictionary<int, int> KillsByType = new();
		/// <summary>One more kill of this NPC type; returns the count of that type.</summary>
		public int AddKill(int npcType) { KillsByType.TryGetValue(npcType, out int n); KillsByType[npcType] = ++n; return n; }
		/// <summary>Times this soldier has fallen in battle (never reset; saved and synced). Feeds the roster-aware chatter.</summary>
		public int Deaths;

		// ---- gear ----
		public SoldierGear Gear = new SoldierGear();

		// ---- home / commander ----
		/// <summary>TileEntity ID of the home barracks (-1 = homeless).</summary>
		public int HomeBarracksId = -1;
		public Point16 HomePos = Point16.NegativeOne;
		/// <summary>Owning player's name (Regulars belong to players). Militia: empty.</summary>
		public string CommanderName = "";

		// ---- duty ----
		/// <summary>
		/// In reserve (demobilized): the record keeps its name, grade, gear and veteran status, but the soldier has no body, takes no orders, draws no wage and holds no
		/// command points until he is recalled. Distinct from <see cref="StoodDown"/>, which is still on the books at half pay. Saved and synced; off for old saves.
		/// </summary>
		public bool Reserve;

		// ---- pay ----
		public int DaysUnpaid;
		public bool StoodDown;
		public bool HazardPaid;
		/// <summary>Wage Mutiny: the soldier is in open revolt over unpaid wages. Saved and synced; only meaningful while LevyConfig.WageMutiny is on.</summary>
		public bool Mutinous;
		/// <summary>Wage Mutiny: back pay the soldier is owed, and how much of it he has already taken by robbery (copper). Saved and synced.</summary>
		public long WageOwed, WageLooted;

		// ---- orders ----
		public SoldierOrder Order = SoldierOrder.Follow;
		public bool HoldFire;
		/// <summary>Squad stance: hold a much wider loose formation (anti-AoE). Saved; off for old saves.</summary>
		public bool SpreadOut;
		/// <summary>Squad stance: pack tightly around the commander and keep fights close. Mutually exclusive with <see cref="SpreadOut"/>. Saved and synced; off for old saves.</summary>
		public bool CloseUp;
		/// <summary>Loadout lock: while set, the soldier keeps his weapons and is skipped by automatic weapon and armor upgrade. Saved and synced; off (auto-upgrade on) for old saves.</summary>
		public bool LoadoutLocked;
		/// <summary>Kit stripped by hand: the Armory issues this levy nothing until he is issued a kit again or loadouts are reset. Saved and synced; off for old saves.</summary>
		public bool Disarmed;
		public Vector2 HoldPos;
		/// <summary>Id of the Mining Claim this levy works while its order is Work (Common/Work), else -1. Saved and synced.</summary>
		public int WorkClaim = -1;
		public Point16 PatrolA = Point16.NegativeOne, PatrolB = Point16.NegativeOne;

		// ---- looks (rolled at enlistment) ----
		public int Hair; public int SkinVariant; public bool Male = true;
		public Color HairColor = new(215, 90, 55), SkinColor = new(255, 125, 90), EyeColor = new(105, 90, 75),
			ShirtColor = new(175, 165, 140), UnderShirtColor = new(160, 180, 215), PantsColor = new(255, 230, 175), ShoeColor = new(160, 105, 60);

		// ---- companion data ----
		/// <summary>Small named integers a companion mod keeps per soldier (the Thorium compat's per-soldier Inspiration maximum). Saved with the record; not sent in the client snapshot. Empty for most soldiers.</summary>
		public Dictionary<string, int> Ext = new();

		// ---- agent body (Common/Agents/Body) ----
		/// <summary>This levy is the body of an LLM agent: it carries a player inventory and takes body actions (mine, place, loot, craft, shop, use items). Only live while the master switch is on (<see cref="Agents.Body.AgentSwitch"/>). Saved; off for old saves.</summary>
		public bool AgentMode;
		/// <summary>An agent levy's chosen speech voice (an id from AgentVoices.json); empty = the agent's default. Saved only on agent records, never sent to clients.</summary>
		public string Voice = "";
		/// <summary>The agent's player inventory (bag, coins, ammo, vanity, banks, bed spawn). Null for every ordinary levy. Saved with the record.</summary>
		public Agents.Body.AgentInventory Agent;
		/// <summary>Combat tactics a commander (an agent through the link, later an order) may set per levy; each is read by the combat brain and ignored while unset, so an ordinary levy fights exactly as before. Not saved.
		/// <see cref="TacKeepTiles"/>: tiles a ranged levy keeps from a hostile (0 = the brain's own standoff). <see cref="TacKiteDir"/>: the way it steps when a hostile gets inside that range (0 = away from the hostile, -1 west, +1 east).
		/// <see cref="TacFocusNpc"/> (an NPC index, -1 = none) and <see cref="TacFocusType"/> (an NPC type, 0 = none): the enemy it prefers over every other target while one is in reach.</summary>
		public float TacKeepTiles; public int TacKiteDir; public int TacFocusNpc = -1; public int TacFocusType;

		// ---- runtime (never saved) ----
		public int BodyIndex = -1;
		public int RespawnTimer;
		public bool Dead;
		public float Fear;
		public int CommanderIndex = -1;
		public HashSet<int> EngagedBosses = new();
		public int LastDeathTick;

		public bool HasBody => BodyIndex >= 0 && BodyIndex < Main.maxNPCs && Main.npc[BodyIndex].active
			&& Main.npc[BodyIndex].ModNPC is Content.NPCs.SoldierNPC s && ReferenceEquals(s.Record, this);

		/// <summary>
		/// HP before the ceiling. A REGULAR mirrors the vanilla player: <see cref="LevyConstants.BaseHp"/> plus every Life Crystal and Life Fruit he has absorbed, and no guide changes it.
		/// A MILITIAMAN takes no crystals: his HP is what the studied guides give him (<see cref="GuideSystem.MilitiaHp"/>). Summed as a long so a damaged save cannot wrap it.
		/// </summary>
		public int RawHp => Kind == SoldierKind.Militia
			? GuideSystem.MilitiaHp
			: (int)Math.Clamp(LevyConstants.BaseHp + (long)LevyConstants.HpPerLifeCrystal * LifeCrystals + (long)LevyConstants.HpPerLifeFruit * LifeFruit, int.MinValue, int.MaxValue);
		/// <summary>
		/// Mana before the ceiling. A REGULAR mirrors the vanilla player: <see cref="LevyConstants.BaseMana"/> plus every Mana Crystal he has absorbed, and no guide changes it.
		/// A MILITIAMAN takes no crystals: his mana is what the studied guides give him (<see cref="GuideSystem.MilitiaMana"/>).
		/// </summary>
		public int RawMana => Kind == SoldierKind.Militia
			? GuideSystem.MilitiaMana
			: (int)Math.Clamp(LevyConstants.BaseMana + (long)LevyConstants.ManaPerCrystal * ManaCrystals, int.MinValue, int.MaxValue);

		/// <summary>
		/// Max HP: <see cref="RawHp"/> held under the hard ceiling of every soldier, <see cref="LevyConstants.MaxSoldierHp"/> (the vanilla player's 500), and never below 1.
		/// No path raises it: it is a pure function of the record, and a body's <c>NPC.lifeMax</c> is pinned to it every tick (see <c>SoldierNPC.PinLifeMax</c>).
		/// </summary>
		public int MaxHp => Math.Clamp(Options.LevyOptions.StatsOn ? Options.LevyOptions.AdjustMaxHp(this, RawHp) : RawHp, 1, LevyConstants.MaxSoldierHp) + ParityLifeBonus;
		/// <summary>Agent bodies only (Common/Agents/Parity/BodyBuffs): the max life and max mana the body's buffs give it this pass (Lifeforce); 0 for every normal levy, never saved.</summary>
		public int ParityLifeBonus, ParityManaBonus;

		/// <summary>The mana pool the crystals (or the guides, for a militiaman) give: <see cref="RawMana"/> held under the ceiling of <see cref="LevyConstants.MaxMana"/> (the vanilla player's 200 from crystals), and never below 0.</summary>
		public int BaseMaxMana => Math.Clamp(RawMana, 0, LevyConstants.MaxMana);

		/// <summary>
		/// Maximum mana the worn gear adds on top of the crystal pool, as on a player (vanilla's 200 is the crystal ceiling; Magic Cuffs, Celestial Cuffs, mana armor and the like add above it): each worn armor piece and
		/// open accessory slot is read through a scratch player's own stat pipeline (<see cref="Levy.Common.Weapons.ArmorDoctrine.GearManaBonus"/>, cached per item type; set bonuses are not counted). 0 with no gear.
		/// </summary>
		public int GearMana
		{
			get
			{
				SoldierGear g = Gear;
				if (g == null) return 0;
				// read a few times a tick by every mana user: recomputed at most twice a second (a gear change shows within 30 ticks)
				uint now = Terraria.Main.GameUpdateCount;
				if (_gearManaStamp != 0 && now - _gearManaStamp < 30u && now >= _gearManaStamp) return _gearMana;
				int open = Math.Min(AccessorySlots, g.Accessories?.Length ?? 0);
				float bonus = global::Levy.Common.Weapons.ArmorDoctrine.GearManaBonus(g.Head, g.Body, g.Legs) + global::Levy.Common.Weapons.ArmorDoctrine.SetManaBonus(g.Head, g.Body, g.Legs); // the pieces, then the full set's own mana
				for (int i = 0; i < open; i++) bonus += global::Levy.Common.Weapons.ArmorDoctrine.GearManaBonus(g.Accessories[i]);
				bonus += global::Levy.Common.Weapons.ArmorDoctrine.GearManaBonus(g.Wings) + global::Levy.Common.Weapons.ArmorDoctrine.GearManaBonus(g.Boots);
				_gearMana = Math.Max(0, (int)bonus); _gearManaStamp = now == 0 ? 1u : now;
				return _gearMana;
			}
		}
		private int _gearMana; private uint _gearManaStamp;
		/// <summary>Forgets the cached gear mana (lab: a check that changes the gear and reads the pool in the same tick).</summary>
		public void InvalidateGearMana() => _gearManaStamp = 0;

		/// <summary>Max mana: the crystal pool (<see cref="BaseMaxMana"/>, never above the vanilla player's 200) plus what the worn gear adds (<see cref="GearMana"/>), the same way a player's pool is built.</summary>
		public int MaxMana => BaseMaxMana + GearMana + ParityManaBonus;

		/// <summary>Accessory slots a soldier of this grade opens: the grade's, plus the Guide to Expertise's, never more than a soldier can carry.</summary>
		public static int AccessorySlotsFor(Grade grade)
		{
			int gradeSlots = LevyConstants.GradeSlots[(int)grade];
			try { gradeSlots = LevySlotMath.GradeSlots(LevyConfig.Get, grade); } catch (Exception) { }
			// every levy has at least two: one for his best mobility accessory, one for his best non-mobility accessory (higher grades keep their extra slots)
			return Math.Max(LevyConstants.MinAccessorySlots, LevySlotMath.Compute(gradeSlots, LevySlotMath.ExpertiseSlots, GuideSystem.ExpertiseRead, LevyProgressionSystem.MilestoneSlots, SoldierGear.AccessorySlots));
		}
		/// <summary>Accessory slots: the grade's, plus the Guide to Expertise's, never more than a soldier can carry.</summary>
		public int AccessorySlots => AgentMode && Agents.Parity.BodyParity.On(this) ? Math.Min(SoldierGear.AccessorySlots, Agents.Parity.BodySlots.PlayerSlots(this)) : AccessorySlotsFor(Grade); // an agent body wears a player's slots (Common/Agents/Parity/BodySlots.cs)
		public int CommandPointCost => Kind == SoldierKind.Militia ? 1 : LevyConstants.GradeCpCost[(int)Grade];
		/// <summary>Command points this soldier occupies right now: <see cref="CommandPointCost"/>, or none while he is in reserve.</summary>
		public int CommandPointsHeld => Reserve ? 0 : CommandPointCost;
		public string RankPrefix => Veteran ? "Sgt." : "Pvt.";

		/// <summary>Compact snapshot for clients (UI): identity, grade, hp, pay state, order, home, gear visual.</summary>
		public void WriteSnapshot(System.IO.BinaryWriter w)
		{
			w.Write(Id); w.Write(Name ?? ""); w.Write((byte)Kind); w.Write((byte)Grade); w.Write((byte)Temperament); w.Write(Veteran);
			w.Write(LifeCrystals); w.Write(LifeFruit); w.Write(ManaCrystals); w.Write(CurrentHp); w.Write(Kills); w.Write(BossFightsSurvived);
			w.Write(HomeBarracksId); w.Write(CommanderName ?? ""); w.Write(DaysUnpaid); w.Write(StoodDown); w.Write((byte)Order); w.Write(HoldFire); w.Write(SpreadOut); w.Write(LoadoutLocked); w.Write(Reserve);
			w.Write(Mutinous); w.Write(WageOwed); w.Write(WageLooted);
			w.Write(Dead); w.Write(RespawnTimer); w.Write(Fear);
			w.Write(Hair); w.Write(SkinVariant); w.Write(Male);
			w.WriteRGB(HairColor); w.WriteRGB(SkinColor); w.WriteRGB(EyeColor); w.WriteRGB(ShirtColor); w.WriteRGB(UnderShirtColor); w.WriteRGB(PantsColor); w.WriteRGB(ShoeColor);
			Gear.WriteVisual(w);
			w.Write(CloseUp); // appended last so the earlier layout is unchanged
			w.Write(Deaths);
			w.Write(Disarmed);
			w.Write(WorkClaim);
		}

		public static SoldierRecord ReadSnapshot(System.IO.BinaryReader r)
		{
			var s = new SoldierRecord();
			s.Id = r.ReadInt32(); s.Name = r.ReadString(); s.Kind = (SoldierKind)r.ReadByte(); s.Grade = (Grade)r.ReadByte(); s.Temperament = (Temperament)r.ReadByte(); s.Veteran = r.ReadBoolean();
			s.LifeCrystals = r.ReadInt32(); s.LifeFruit = r.ReadInt32(); s.ManaCrystals = r.ReadInt32(); s.CurrentHp = r.ReadInt32(); s.Kills = r.ReadInt32(); s.BossFightsSurvived = r.ReadInt32();
			s.HomeBarracksId = r.ReadInt32(); s.CommanderName = r.ReadString(); s.DaysUnpaid = r.ReadInt32(); s.StoodDown = r.ReadBoolean(); s.Order = (SoldierOrder)r.ReadByte(); s.HoldFire = r.ReadBoolean(); s.SpreadOut = r.ReadBoolean(); s.LoadoutLocked = r.ReadBoolean(); s.Reserve = r.ReadBoolean();
			s.Mutinous = r.ReadBoolean(); s.WageOwed = r.ReadInt64(); s.WageLooted = r.ReadInt64();
			s.Dead = r.ReadBoolean(); s.RespawnTimer = r.ReadInt32(); s.Fear = r.ReadSingle();
			s.Hair = r.ReadInt32(); s.SkinVariant = r.ReadInt32(); s.Male = r.ReadBoolean();
			s.HairColor = r.ReadRGB(); s.SkinColor = r.ReadRGB(); s.EyeColor = r.ReadRGB(); s.ShirtColor = r.ReadRGB(); s.UnderShirtColor = r.ReadRGB(); s.PantsColor = r.ReadRGB(); s.ShoeColor = r.ReadRGB();
			s.Gear.ReadVisual(r);
			s.CloseUp = r.ReadBoolean();
			s.Deaths = r.ReadInt32();
			s.Disarmed = r.ReadBoolean();
			s.WorkClaim = r.ReadInt32();
			return s;
		}

		public TagCompound Save()
		{
			var tag = new TagCompound
			{
				["id"] = Id, ["name"] = Name, ["kind"] = (byte)Kind, ["grade"] = (byte)Grade, ["temp"] = (byte)Temperament, ["vet"] = Veteran,
				["lc"] = LifeCrystals, ["lf"] = LifeFruit, ["mc"] = ManaCrystals, ["hp"] = CurrentHp, ["mana"] = Mana, ["kills"] = Kills, ["deaths"] = Deaths, ["bosses"] = BossFightsSurvived,
				["gear"] = Gear.Save(), ["home"] = HomeBarracksId, ["homeX"] = (int)HomePos.X, ["homeY"] = (int)HomePos.Y, ["cmd"] = CommanderName ?? "",
				["unpaid"] = DaysUnpaid, ["stood"] = StoodDown, ["hazard"] = HazardPaid, ["reserve"] = Reserve,
				["mutiny"] = Mutinous, ["owed"] = WageOwed, ["looted"] = WageLooted,
				["order"] = (byte)Order, ["holdFire"] = HoldFire, ["spread"] = SpreadOut, ["closeUp"] = CloseUp, ["loadoutLock"] = LoadoutLocked, ["disarmed"] = Disarmed, ["holdX"] = HoldPos.X, ["holdY"] = HoldPos.Y,
				["pAX"] = (int)PatrolA.X, ["pAY"] = (int)PatrolA.Y, ["pBX"] = (int)PatrolB.X, ["pBY"] = (int)PatrolB.Y,
				["hair"] = Hair, ["skinVar"] = SkinVariant, ["male"] = Male,
				["ext"] = SaveExt(),
				["cHair"] = HairColor, ["cSkin"] = SkinColor, ["cEye"] = EyeColor, ["cShirt"] = ShirtColor, ["cUnder"] = UnderShirtColor, ["cPants"] = PantsColor, ["cShoe"] = ShoeColor,
			};
			if (KillsByType.Count > 0) tag["killsByType"] = SaveKillsByType();
			if (WorkClaim >= 0) tag["workClaim"] = WorkClaim;   // only a working levy carries this key
			if (!string.IsNullOrEmpty(Voice)) tag["voice"] = Voice;
			if (AgentMode) tag["agentMode"] = true;            // only agent records carry these keys: an ordinary record saves exactly as before
			if (Agent != null) tag["agent"] = Agent.Save();
			return tag;
		}

		private TagCompound SaveKillsByType()
		{
			var tag = new TagCompound();
			foreach (var kv in KillsByType)
			{
				if (kv.Value <= 0) continue;
				string key = kv.Key < Terraria.ID.NPCID.Count ? kv.Key.ToString() : Terraria.ModLoader.NPCLoader.GetNPC(kv.Key)?.FullName;
				if (key != null) tag[key] = kv.Value;
			}
			return tag;
		}

		private static void LoadKillsByType(SoldierRecord r, TagCompound tag)
		{
			foreach (var kv in tag)
			{
				if (kv.Value is not int v || v <= 0) continue;
				int type;
				if (int.TryParse(kv.Key, out int vt)) type = vt;
				else if (Terraria.ModLoader.ModContent.TryFind<Terraria.ModLoader.ModNPC>(kv.Key, out var mn)) type = mn.Type;
				else continue; // the mod is gone
				r.KillsByType[type] = v;
			}
		}

		private TagCompound SaveExt()
		{
			var tag = new TagCompound();
			if (Ext != null) foreach (var kv in Ext) tag[kv.Key] = kv.Value;
			return tag;
		}

		public static SoldierRecord Load(TagCompound t)
		{
			var r = new SoldierRecord
			{
				Id = t.GetInt("id"), Name = t.GetString("name"), Kind = (SoldierKind)t.GetByte("kind"), Grade = (Grade)t.GetByte("grade"),
				Temperament = (Temperament)t.GetByte("temp"), Veteran = t.GetBool("vet"),
				LifeCrystals = t.GetInt("lc"), LifeFruit = t.GetInt("lf"), ManaCrystals = t.GetInt("mc"), CurrentHp = t.GetInt("hp"), Mana = t.GetInt("mana"),
				Kills = t.GetInt("kills"), Deaths = t.GetInt("deaths"), BossFightsSurvived = t.GetInt("bosses"),
				Gear = SoldierGear.Load(t.GetCompound("gear")), HomeBarracksId = t.GetInt("home"), HomePos = new Point16(t.GetInt("homeX"), t.GetInt("homeY")),
				CommanderName = t.GetString("cmd"), DaysUnpaid = t.GetInt("unpaid"), StoodDown = t.GetBool("stood"), HazardPaid = t.GetBool("hazard"), Reserve = t.GetBool("reserve"),
				Mutinous = t.GetBool("mutiny"), WageOwed = t.GetLong("owed"), WageLooted = t.GetLong("looted"),
				Order = (SoldierOrder)t.GetByte("order"), HoldFire = t.GetBool("holdFire"), SpreadOut = t.GetBool("spread"), CloseUp = t.GetBool("closeUp"), LoadoutLocked = t.GetBool("loadoutLock"), Disarmed = t.GetBool("disarmed"), HoldPos = new Vector2(t.GetFloat("holdX"), t.GetFloat("holdY")),
				PatrolA = new Point16(t.GetInt("pAX"), t.GetInt("pAY")), PatrolB = new Point16(t.GetInt("pBX"), t.GetInt("pBY")),
				Hair = t.GetInt("hair"), SkinVariant = t.GetInt("skinVar"), Male = t.GetBool("male"),
			};
			if (t.ContainsKey("cHair")) { r.HairColor = t.Get<Color>("cHair"); r.SkinColor = t.Get<Color>("cSkin"); r.EyeColor = t.Get<Color>("cEye"); r.ShirtColor = t.Get<Color>("cShirt"); r.UnderShirtColor = t.Get<Color>("cUnder"); r.PantsColor = t.Get<Color>("cPants"); r.ShoeColor = t.Get<Color>("cShoe"); }
			if (t.ContainsKey("ext")) { foreach (var kv in t.GetCompound("ext")) if (kv.Value is int v) r.Ext[kv.Key] = v; }
			if (t.ContainsKey("killsByType")) LoadKillsByType(r, t.GetCompound("killsByType"));
			if (t.ContainsKey("workClaim")) r.WorkClaim = t.GetInt("workClaim");
			if (t.ContainsKey("voice")) r.Voice = t.GetString("voice");
			if (t.ContainsKey("agentMode")) r.AgentMode = t.GetBool("agentMode");
			if (t.ContainsKey("agent")) r.Agent = Agents.Body.AgentInventory.Load(t.GetCompound("agent"));
			if (r.CurrentHp <= 0) r.CurrentHp = r.MaxHp;
			r.CurrentHp = Math.Min(r.CurrentHp, r.MaxHp); // an older save may hold more than the hard ceiling allows
			r.Mana = Math.Clamp(r.Mana, 0, r.MaxMana);
			if (!t.ContainsKey("homeX")) r.HomePos = Point16.NegativeOne;
			return r;
		}
	}
}
