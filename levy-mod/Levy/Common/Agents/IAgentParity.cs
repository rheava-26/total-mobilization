using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace Levy.Common.Agents
{
	/// <summary>Tool text for a body action: the link shows it to the agent (a method of <see cref="IAgentParity"/> or any body class).</summary>
	[AttributeUsage(AttributeTargets.Method)]
	public sealed class AgentDocAttribute : Attribute { public readonly string Text; public AgentDocAttribute(string text) { Text = text; } }

	/// <summary>Tool text for one parameter of a body action.</summary>
	[AttributeUsage(AttributeTargets.Parameter)]
	public sealed class AgentParamAttribute : Attribute { public readonly string Text; public AgentParamAttribute(string text) { Text = text; } }

	/// <summary>
	/// The rest of what a player can do, as clean body capabilities (the "parity" actions): fishing, pylons, minecarts, wire, trees and plants, town NPCs, the Money Trough and Void Bag, and the combat tactics
	/// the levy brain reads. Every method follows <see cref="IAgentBody"/>'s rules: it starts now, runs over ticks (<see cref="IAgentBody.IsBusy"/>), and a refusal comes back at once as Ok=false with the reason.
	/// The tactics setters (<see cref="KeepRange"/>, <see cref="Kite"/>, <see cref="Focus"/>, <see cref="FightWith"/>) act at once and work while another action runs. Nothing here needs the HTTP link:
	/// <c>(AgentBodies.Get(id) as IAgentParity)</c>; the link only lists the methods as tools.
	/// </summary>
	public interface IAgentParity
	{
		// ---- fishing ----
		[AgentDoc("Fish: walk to the pond, cast the rod in the bag with bait from the bag, wait for a bite, reel in, and repeat until catches or seconds run out. The bobber is the real one: catches follow your fishing power, the bait, the water, your biome and depth. Crates, quest fish and junk go to the bag.")]
		AgentActionResult Fish([AgentParam("a water tile of the pond to fish in; omit for the nearest pond with enough water")] Point? water = null, [AgentParam("stop after this many catches")] int catches = 1, [AgentParam("give up after this many seconds")] int seconds = 120);
		[AgentDoc("Cast the rod once toward a water tile (needs a rod and bait in the bag; you must be within about 25 tiles of the water). The line then waits for a bite; reel_in pulls it.")]
		AgentActionResult Cast([AgentParam("a water tile to cast at")] Point water);
		[AgentDoc("Reel the line in now. On a bite this lands the catch in the bag (a crate, a quest fish, junk or a monster); without a bite the line just comes back.")]
		AgentActionResult ReelIn();

		// ---- travel ----
		[AgentDoc("Teleport pylon to pylon by the vanilla rules: you must stand at a pylon, both pylons need enough town NPCs living near them, no boss or invasion danger, and the destination's biome rule must hold. pylon_list shows the pylons.")]
		AgentActionResult UsePylon([AgentParam("the tile of the destination pylon (from pylon_list)")] Point pylon);
		[AgentDoc("List the pylons of the world (type and tile) and which of them you could reach now, with the rule that blocks the rest.")]
		AgentActionResult PylonList();

		// ---- minecarts ----
		[AgentDoc("Lay Minecart Track from one tile to another with the Minecart Track item from the bag (one item per piece): a flat run, rising or falling one tile per tile like vanilla's ramps. Walks along placing each piece; stops and says why when it cannot place one.")]
		AgentActionResult PlaceTrack([AgentParam("first track tile")] Point from, [AgentParam("last track tile (same row, or any row for a ramp: the track climbs one tile per tile first, then runs flat)")] Point to);
		[AgentDoc("Ride a minecart along the track to a destination tile: walks to the nearest track piece, mounts your equipped cart (or a cart in the bag, else the default Minecart) on the track as vanilla's track mounting does, and rides by vanilla's own track physics (ramps, boosters, bumpers) until you are at the destination. Tells you where and why when the track ends first.")]
		AgentActionResult RideTrack([AgentParam("a tile on the track (or within 3 tiles of it) to ride to")] Point destination);

		// ---- gravity ----
		[AgentDoc("Flip gravity like pressing up with a Gravitation Potion active (or a Gravity Globe worn): you fall to the ceiling and walk on it; flip again to fall back. The potion ending flips you back. While flipped, go_to is refused: use walk_ceiling to move along the ceiling.")]
		AgentActionResult FlipGravity();
		[AgentDoc("While gravity is flipped, walk along the ceiling to a tile column (the ceiling run must be unbroken to it; it stops at a wall or a gap).")]
		AgentActionResult WalkCeiling([AgentParam("tile x to walk to along the ceiling")] int tileX);

		// ---- trees and plants ----
		[AgentDoc("Shake a tree: walks to its foot and shakes the trunk so it drops what a shaken tree drops by vanilla's rules (acorns, apples and other fruit, coins, critters). A shake drops something only by chance, and a tree can be shaken once a day.")]
		AgentActionResult ShakeTree([AgentParam("a trunk tile of the tree")] Point tile);
		[AgentDoc("Cut grass or a plant at a tile with a pickaxe or sword from the bag so it drops what it drops (seeds from tall grass, herbs). Walks within reach first.")]
		AgentActionResult CutPlant([AgentParam("tile of the grass or plant")] Point tile);
		[AgentDoc("Plant a seed from the bag at a tile (an acorn, a herb's seeds); vanilla's planting rule decides and is named when it refuses (a herb needs a planter box or its soil).")]
		AgentActionResult Plant([AgentParam("tile to plant at (the tile above the soil or planter box)")] Point tile, [AgentParam("item type of the seed; 0 = the first seed in the bag")] int seed = 0);
		[AgentDoc("Harvest a herb: cuts it so the herb and its seeds drop into the bag. Refuses an immature or not yet blooming herb, naming its stage.")]
		AgentActionResult Harvest([AgentParam("the tile of the herb")] Point tile);

		// ---- wire ----
		[AgentDoc("Place wire on a tile with a wrench from the bag (a Wrench for red, Blue/Green/Yellow Wrench for the others, or a Multicolor Wrench for red) and Wire in the bag. Walks within reach first.")]
		AgentActionResult PlaceWire([AgentParam("tile to wire")] Point tile, [AgentParam("red | blue | green | yellow")] string color = "red");
		[AgentDoc("Cut all the wire on a tile with a Wire Cutter from the bag. Walks within reach first.")]
		AgentActionResult CutWire([AgentParam("tile to cut")] Point tile);
		[AgentDoc("Place (put=true) an Actuator from the bag on a block, or take one off (put=false) with a Wire Cutter. Walks within reach first.")]
		AgentActionResult Actuate([AgentParam("tile of the block")] Point tile, [AgentParam("true to place an actuator, false to take it off")] bool put = true);

		// ---- town NPCs ----
		[AgentDoc("Give a town NPC a room: the housing check on the room around the tile names what is missing (enclosed frame, walls, chair, table, light, door); a valid room is assigned as the housing menu does.")]
		AgentActionResult AssignRoom([AgentParam("NPC index from status")] int npcIndex, [AgentParam("a tile inside the house")] Point tile);
		[AgentDoc("Talk to the Angler: with no quest fish in the bag it reads today's quest; with the quest fish it turns it in and the reward goes to the bag (one quest a day). Walks to him first.")]
		AgentActionResult AnglerQuest([AgentParam("the Angler's NPC index")] int npcIndex);
		[AgentDoc("Ask the Tax Collector for the money collected for you (50 copper a minute per housed town NPC, up to 25 gold); paid in coins to the bag. Walks to him first.")]
		AgentActionResult CollectTaxes([AgentParam("the Tax Collector's NPC index")] int npcIndex);
		[AgentDoc("Use the nearest Party Center (within 100 tiles) to start the world's party, or end it; walks to it first. Refuses when there is none.")]
		AgentActionResult StartParty();
		[AgentDoc("The Guide's recipe help in one line: what an item is made of, at which stations, and what it goes into. No walking. The recipes tool lists them fully with have/need counts.")]
		AgentActionResult GuideLookup([AgentParam("item name (any case) or item id")] string item);

		// ---- combat tactics (act at once, even while another action runs) ----
		[AgentDoc("The range to keep from enemies, in tiles: a ranged body backs off when an enemy is closer. 0 gives it back to the combat AI's own.")]
		AgentActionResult KeepRange([AgentParam("tiles; 0 = default")] float tiles);
		[AgentDoc("Which way the body steps when an enemy gets inside the kept range: away (default) | west | east.")]
		AgentActionResult Kite([AgentParam("away | west | east")] string direction);
		[AgentDoc("Make the combat AI prefer one enemy over every other while it is in reach: an NPC index or an NPC type id (not both). With neither it clears the focus.")]
		AgentActionResult Focus([AgentParam("NPC index from status, or -1")] int npcIndex = -1, [AgentParam("NPC type id, or 0")] int npcType = 0);
		[AgentDoc("Choose the weapon the combat AI fights with: a bag slot (or -1 to leave it), and optionally a bag slot of ammo.")]
		AgentActionResult FightWith([AgentParam("bag slot of the weapon, or -1")] int weaponSlot, [AgentParam("bag slot of the ammo, or -1")] int ammoSlot = -1);
	}

	public static class AgentParityBodies
	{
		/// <summary>The parity actions of an agent-mode levy's body, or null.</summary>
		public static IAgentParity Get(int levyId) => AgentBodies.Get(levyId) as IAgentParity;
	}
}
