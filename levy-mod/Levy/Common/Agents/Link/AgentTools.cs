using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.ModLoader;
using Levy.Common.Agents.Body;
using Terraria.Localization;
using Levy.Common.Agents.Perception;
using Levy.Common.Agents.Scripts;
using Levy.Common.Soldiers;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// The tools an agent has, and nothing else. Every tool acts as the calling agent (its token) on its own body and its own senses.
	/// The body actions are passed through generically: every public method of <see cref="IAgentBody"/> (and of any further IAgent* interface the body implements)
	/// that returns <see cref="AgentActionResult"/> is a tool named "body_&lt;method&gt;" with its parameters, so new body actions appear without changes here.
	/// </summary>
	public static class AgentTools
	{
		/// <summary>The longest a wait_for_event holds the call: the Claude Code client abandons an MCP tool call after 60 s.</summary>
		public const double MaxWaitS = 45;
		private static string StrArg(JObject j, string k) { var t = j[k]; if (t == null || t.Type == JTokenType.Null) return null; if (t.Type != JTokenType.String && t.Type != JTokenType.Integer) throw new ArgumentException($"{k} must be text, got {t.Type.ToString().ToLowerInvariant()} {t}"); return (string)t; }
		private sealed class Spec { public string Name, Desc; public JObject Schema; public bool MainThread = true; public Func<Agent, JObject, object> Run; public Func<Agent, JObject, Task<object>> RunAsync; public bool Answers = true; }
		private static Dictionary<string, Spec> _specs;

		private static JObject Schema(params (string Name, string Type, string Desc, bool Req)[] ps)
		{
			var props = new JObject(); var req = new JArray();
			foreach (var p in ps)
			{
				var o = new JObject { ["description"] = p.Desc };
				if (p.Type == "point") { o["type"] = "array"; o["items"] = new JObject { ["type"] = "integer" }; o["minItems"] = 2; o["maxItems"] = 2; }
				else if (p.Type == "string[]") { o["type"] = "array"; o["items"] = new JObject { ["type"] = "string" }; }
				else if (p.Type == "object[]") { o["type"] = "array"; o["items"] = new JObject { ["type"] = "object" }; }
				else if (p.Type == "item") o["type"] = new JArray("integer", "string");
				else if (p.Type == "object") o["type"] = "object";
				else if (p.Type != "any") o["type"] = p.Type;
				props[p.Name] = o; if (p.Req) req.Add(p.Name);
			}
			var s = new JObject { ["type"] = "object", ["properties"] = props };
			if (req.Count > 0) s["required"] = req;
			return s;
		}

		private static Dictionary<string, Spec> Specs()
		{
			if (_specs != null) return _specs;
			var d = new Dictionary<string, Spec>();
			void Add(Spec s) => d[s.Name] = s;
			Add(new Spec { Name = "status", Answers = false, Desc = "What your screen and HUD show now: your body (HP, mana, defense, buffs, gear, action), bag, time and place, notable lit tiles with coordinates, enemies, allies, sounds, terrain, info accessories, your explored map. 'text' is the readable summary.", Schema = Schema(("verbose", "boolean", "longer lists", false)), Run = (a, j) => StatusBuilder.Build(a, (bool?)j["verbose"] ?? false) });
			Add(new Spec { Name = "look", Answers = false, Desc = "A picture of the tiles around you with their world coordinates (PNG). A line every 5 tiles and a numbered line every 10 mark x and y, and your own tile is marked. The text names every tile type in view with its colour and an example tile; black is unseen and dim was seen before. x, y (centre tile) with w, h (tiles) look at one spot; what = minimap | inventory | map gives text instead.", Schema = Schema(("what", "string", "screen (default), minimap, inventory, map", false), ("x", "integer", "centre tile x of the view (default: your tile)", false), ("y", "integer", "centre tile y of the view (default: your tile)", false), ("w", "integer", "view width in tiles (default 100, max 160)", false), ("h", "integer", "view height in tiles (default 60, max 100)", false), ("px", "integer", "pixels per tile (4-24; default fits the view in about 1300 x 800)", false), ("grid", "boolean", "false draws no grid lines (default true)", false)), Run = Look });
			Add(new Spec { Name = "say", Desc = "Say something in chat as your character (everyone in the world sees it, and it shows over your head). Works while you are dead. Address a teammate with @id.", Schema = Schema(("text", "string", "what to say (max 300 chars)", true)), Run = Say });
			Add(new Spec { Name = "set_voice", Desc = "Choose the voice your chat lines are spoken in (the human hears them on their own computer). Call it once; the choice is saved with your character. With no argument it lists the voices with a plain description each and shows yours.", Schema = Schema(("voice", "string", "a voice id from the list; leave out to see the list", false)), Run = AgentVoice.SetVoiceTool });
			Add(new Spec { Name = "read_chat", Answers = false, Desc = "Chat lines since you last read (or the last n).", Schema = Schema(("last", "integer", "return the last n lines instead", false)), Run = ReadChat });
			Add(new Spec { Name = "set_tactics", Desc = "Combat and standing tactics for Levy's AI fighting for you: stance (aggressive = also hunts what it sees | normal and defensive = fights what comes within reach, stays put | passive and off = the combat AI off: never attacks or chases by itself, your own item use still fights), order (hold|free|search; follow is the same as hold, the Levy follow order never moves an agent body), spread (true = keep apart), retreat_hp (percent; also your hp_low wake threshold), plus your own rules for range, potions, explosives and sentries kept as notes the scripts honour.", Schema = Schema(("stance", "string", "aggressive | normal | defensive | passive | off (passive and off: the combat AI never attacks or chases by itself)", false), ("order", "string", "hold | free | search (follow is the same as hold)", false), ("retreat_hp", "integer", "HP percent", false), ("spread", "boolean", "", false), ("range", "string", "distance to keep from enemies: close | mid | far | tiles | default", false), ("kite", "string", "away | west | east: which way to step back", false), ("weapon", "integer", "bag slot of the weapon to fight with", false), ("ammo", "integer", "bag slot of the ammo", false), ("potions", "string", "standing potion rules, joined with ';': 'healing below 40%', 'mana below 25%', 'keep ironskin up during fights' (fights | bosses | always). Drunk from your bag through the real item use, Potion Sickness included", false), ("explosives", "string", "boss | crowd:N | never: throw a carried explosive at the nearest enemy", false), ("sentries", "string", "fight | boss | never: place a carried sentry", false), ("focus", "string", "enemy to focus: its name, an npc index, or none", false), ("heal_below", "integer", "drink the best healing potion carried below this HP percent", false), ("buff_potions", "string", "fight | boss | never: drink carried buff potions when a fight / boss starts", false), ("flee", "boolean", "below retreat_hp: stop the script and go home", false), ("summon", "string", "fight | boss | never: use a carried minion staff", false)), Run = (a, j) => { string r = ApplyTactics(a, j); return new JObject { ["tactics"] = JObject.FromObject(a.Tactics), ["note"] = r }; } });
			Add(new Spec { Name = "run_script", Desc = "Start a goal script that runs on its own (replacing any running script) until done, stuck, or a stop condition. It pauses while you fight and resumes after. Scripts: explore {direction: W|E|surface|cave|down, loot_pots, loot_chests, mine:[ore names]|'all', stop_at_night (default true), avoid_hostile_biomes (default true: stops at the edge of Crimson, Corruption and the Hallow)}; mine_until {item, count}; gather {what: wood|stars|herbs, count}; follow {who: a human's name (default: the first human in the world), distance: tiles to keep (default 8)} (walk behind a player, ends when they leave); join {who, leash: tiles (default 45)} (go to where the human is and explore alongside, looting and mining what is valuable, never farther than the leash from them); every script except guard, farm and the builders also takes detour_loot (default true; false = stick to the job): it turns aside for chests, pots, crystals and valuable ore (gold, platinum and up, gems, modded ore) it passes, but never from a chest your team placed, one inside a valid house or one near home; go_to {place: 'x,y' | home | <agent id> | <remembered kind/name>, travel (default true: the body holds its fire and walks past enemies while its HP is over half; false lets the fight AI chase)}; return_home {travel} (a recall item in the bag, such as a Magic Mirror or a Recall Potion, takes the body home first; otherwise it walks and climbs); climb_out {y?} (up out of a shaft or cave to the surface, or to tile row y: rope from the bag hung and climbed first, then platforms from the bag, made from Wood in the bag when needed, then blocks, then dug stairs; it says what is missing; go_to and return_home climb the same way when the goal is more than a jump up); guard {x, y, radius, time_s}; shelter {depth: 4-6 (default 4), until: dawn|told, open} (the night box: digs a pit 2 wide beside or under you with your pickaxe, steps in and roofs it with blocks from the bag, out of reach of what walks and flies above; it opens at dawn and climbs out; until told it ends once covered; {open:true} opens it now); build_room {x, y, w, h (3 or 4), door_side (left|right), block, wall, door, chair, table, torch} (x,y = the bottom-left floor tile; the door goes in last from outside, ground in the way is mined: keep a pickaxe in the bag, so the body ends outside the finished room); build {template: room|bridge|arena|tiles, x, y, length, rows, spacing, item, campfire_every, lantern_every, tiles:[[dx,dy,item]]}; farm {x, y, radius, time_s}; stance {same as set_tactics}. stop: {items:{name:n}, time_s, hp_below_pct, inventory_full, enemy_seen: true|[names], boss, night, day, event, stuck}. Scripts do routine work best (mining, exploring, building, with fights and resupply handled); use queue for exact moves.", Schema = Schema(("name", "string", "script name", true), ("args", "object", "script arguments", false), ("stop", "object", "stop conditions", false)), Run = RunScript });
			Add(new Spec { Name = "cancel_script", Desc = "Stop the running script or queue and the body action it is running (a dig_to, a walk). Also stops a body action started by hand when no script runs. Scripts do routine work best, so stop one for a clear reason, such as danger about to hit you; it can be done at any time.", Schema = Schema(), Run = (a, j) => { string act = a.Body?.IsBusy == true ? a.Body.CurrentAction : null; bool script = ScriptEngine.Cancel(a, "cancelled by the agent"); return new JObject { ["cancelled"] = script, ["body_action_cancelled"] = act, ["note"] = script ? (act != null ? "script and " + act + " stopped" : "script stopped") : act != null ? "no script was running; " + act + " stopped" : "nothing was running" }; } });
			Add(new Spec { Name = "cancel_action", Desc = "Stop the body action now running (a dig_to, go_to, mine, craft...) without touching a running script (a script starts its next step on its own; use cancel_script to stop both).", Schema = Schema(), Run = (a, j) => { var b = a.Body ?? throw new ArgumentException("no body attached to this agent"); string act = b.IsBusy ? b.CurrentAction : null; if (act != null) b.Cancel(); return new JObject { ["cancelled"] = act, ["note"] = act != null ? act + " stopped" : "no body action was running" }; } });
			Add(new Spec { Name = "recipes", Answers = false, Desc = "The crafting menu and the Guide's recipe book. No arguments: what you can craft now with the bag and the stations in reach. item='Wood Wall': every recipe that makes it (mode makes) or, with mode='uses', every recipe that takes it. Each recipe shows its index, result and stack, ingredients with have/need counts (groups show as 'Any Wood'), and its stations with whether each is in reach. Then craft with body_craft item=... or recipe_index=...", Schema = Schema(("mode", "string", "craftable (default with no item) | makes (default with an item) | uses", false), ("item", "string", "item name (any case, a unique part is enough) or item id", false), ("search", "string", "keep only recipes whose result name contains this", false), ("limit", "integer", "recipes to list (default 25, max 100)", false)), Run = (a, j) => new JObject { ["recipes"] = RecipeBook.Query(a.Body as AgentBody ?? throw new ArgumentException("this body has no crafting menu"), (string)j["mode"], StrArg(j, "item"), StrArg(j, "search"), (int?)j["limit"] ?? 0) } });
			Add(new Spec { Name = "peek_chest", Answers = false, Desc = "List what a nearby chest holds without opening or taking anything. No arguments: the nearest chest you have seen. chest=<index> or tile=[x,y] names one. It must be within reach or within radius tiles (default 40, at most 120) and seen by you. A locked chest says so and shows nothing. What you see is remembered (see chests). Take things with body_take_from_chest.", Schema = Schema(("chest", "integer", "chest index (from status or look)", false), ("tile", "point", "any tile of the chest [x, y]", false), ("radius", "integer", "how far away a seen chest may be (default 40, max 120)", false)), Run = (a, j) => AgentChestPeek.Run(a, j) });
			Add(new Spec { Name = "chests", Answers = false, Desc = "The chests (and Magic Storage networks) you remember: each with its contents as you last saw them (peek_chest, an open, your own take or put) and how long ago, nearest first. item='torch' keeps the chests where that name was seen; chest=<index> names one. It is memory, not a look: contents may have changed since, and peek_chest looks again.", Schema = Schema(("item", "string", "only chests where an item with this name (or part of it) was seen", false), ("chest", "integer", "one chest by index", false)), Run = (a, j) => AgentChestMemory.Run(a, j) });
			Add(new Spec { Name = "shop", Desc = AgentShop.Desc, Schema = Schema(("npc", "any", "a town NPC's name or npc index (status lists them); leave out for the nearest shopkeeper on screen", false), ("buy", "any", "an item name or shop slot to buy", false), ("count", "integer", "how many to buy (default 1)", false)), Run = AgentShop.Run });
			if (AgentStorage.Loaded) // Magic Storage: the tools exist only when the mod is loaded
			{
				Add(new Spec { Name = "storage", Answers = false, Desc = AgentStorage.ListDesc, Schema = Schema(("search", "string", "part of an item name", false), ("limit", "integer", "how many kinds to list (default 40)", false)), Run = AgentStorage.List });
				Add(new Spec { Name = "storage_deposit", Desc = AgentStorage.DepositDesc, Schema = Schema(("bag_slot", "integer", "the bag slot to put in", false), ("item", "string", "an item name in your bag", false), ("count", "integer", "how many (default all of them)", false), ("all", "boolean", "every bag item outside the hotbar that is not favourited", false)), Run = AgentStorage.Deposit });
				Add(new Spec { Name = "storage_withdraw", Desc = AgentStorage.WithdrawDesc, Schema = Schema(("item", "string", "the item's name", true), ("count", "integer", "how many (default one full stack)", false)), Run = AgentStorage.Withdraw });
				Add(new Spec { Name = "storage_craft", Desc = AgentStorage.CraftDesc, Schema = Schema(("item", "string", "what to make; leave out to list what can be made", false), ("times", "integer", "how many crafts (default 1)", false), ("recipe_index", "integer", "pick one recipe when several make the item", false), ("search", "string", "with no item: part of a result's name", false), ("limit", "integer", "with no item: how many recipes to list (default 25)", false)), Run = AgentStorage.Craft });
			}
			Add(new Spec { Name = "script_status", Answers = false, Desc = "The running script's or queue's progress; when none runs, how the last one ended (for a queue: the refused step, its reason and the steps that did not run).", Schema = Schema(("details", "boolean", "true: every queue step's outcome line, the steps that did not run and the skipped ones (the default answer is compact)", false)), Run = (a, j) => { bool full = (bool?)j["details"] == true; return (full ? a.Script?.DescribeFull() : a.Script?.Describe()) ?? (a.LastScript != null ? new JObject(full && a.LastScriptFull != null ? a.LastScriptFull : a.LastScript) { ["script"] = "none", ["running"] = false, ["note"] = "no script is running; this is how the last one ended" } : new JObject { ["script"] = "none" }); } });
			Add(new Spec { Name = "wait_for_event", Answers = false, MainThread = false, Desc = "Sleep until something happens to you (hit (the damage and what dealt it), hp_low, fight_losing (a fight you are losing: who hits you, how hard, your life, whether your hits hurt them), breath_low (under water with a third of your breath or less: the seconds left and the nearest air), death, respawn, enemy_seen, boss_seen, script_progress/done/stuck, chest_found, crystal_found, statue_found, house_found, ore_found, place_found, ally_found, human_joined/left/near/away/hurt/died/biome/ping/emote, check_in, action_done and action_failed (a body action you started has ended: the result or the reason it failed), chat addressed to you, nightfall, daybreak, event_start/end) or the timeout. Returns the events, oldest first. world_paused=true on an event means the world is frozen until you act or call resume.", Schema = Schema(("timeout_s", "number", "max seconds to wait (default 30, max 45: longer waits are cut at 45 s because the client gives up on a tool call after 60 s; call again to keep waiting)", false), ("kinds", "string[]", "only wake for these kinds (others are still returned); the group names interesting and people stand for their kinds", false)), RunAsync = Wait });
			Add(new Spec { Name = "wake_rules", Desc = "Which event kinds wake you from wait_for_event (others still queue and are returned with the next wake), and an optional periodic 'report' event with your status every report_min minutes of game time (0 = off). By default every kind wakes you, the finds too (chest_found, crystal_found, statue_found, house_found, ore_found, place_found, ally_found) and the people (human_*). The group names interesting and people stand for their kinds; check_in always wakes. No arguments: show the current rules and every kind.", Schema = Schema(("kinds", "string[]", "kinds that wake you; empty or omitted = all; the group names interesting and people expand to their kinds", false), ("report_min", "number", "minutes between report events, 0 = off", false)), Run = (a, j) =>
			{
				if (j["kinds"] is JArray k) a.WakeOn = k.Count == 0 ? null : ExpandKinds(k.Select(x => (string)x));
				if (j["report_min"] != null) { a.ReportEveryTicks = (uint)Math.Max(0, (double)j["report_min"] * 3600); a.LastReportTick = Main.GameUpdateCount; }
				return StatusBuilder.WakeRules(a);
			} });
			var timerSchema = Schema(("name", "string", "a name for this timer, so it can be listed and cancelled (default t1, t2...)", false), ("at", "string", "wake at an in-game clock time: dawn (04:30), dusk (19:30), noon, midnight, or HH:MM (24 h)", false), ("in_s", "number", "wake after this many real seconds", false), ("in_game_min", "number", "wake after this many in-game minutes (one is 1 s at normal speed)", false), ("in_game_hours", "number", "wake after this many in-game hours", false),
				("when", "string", "wake when a condition holds, in the queue's condition language: hp < 40%, dist:Montiago > 40 (tiles to a person), bag:Wood >= 50, enemy:Zombie > 0, enemies == 0, time == day, biome == jungle, x/y, mana", false), ("repeat", "boolean", "true: keep waking (every day at that time, every interval, or each time the condition becomes true anew)", false), ("note", "string", "text delivered with the wake-up, to remind you why", false), ("list", "boolean", "list your timers", false), ("cancel", "string", "the name of a timer to remove, or all", false));
			Add(new Spec { Name = "timer", Desc = "Wake me later: set a named timer that delivers a 'timer' event, which always wakes wait_for_event. Give ONE of at (dawn|dusk|noon|midnight|HH:MM in-game), in_s (real seconds), in_game_min / in_game_hours, or when (a condition: 'hp < 40%', 'dist:Calypso > 30', 'bag:Iron Ore >= 20', 'enemy:Slime > 0', 'enemies == 0', 'time == night', 'biome == snow'). repeat:true repeats; note is returned with the wake-up. With no arguments (or list:true) it lists your timers; cancel:<name> or cancel:all removes them.", Schema = timerSchema, Run = (a, j) => AgentTimers.Call(a, j) });
			Add(new Spec { Name = "wake_at", Desc = "The same as timer (an alias): wake me at an in-game time (dawn, dusk, noon, midnight, HH:MM), after real seconds or in-game minutes, or when a condition holds.", Schema = timerSchema, Run = (a, j) => AgentTimers.Call(a, j) });
			Add(new Spec { Name = "set_bounds", Desc = Bounds.Vocabulary + " Your default leash: every script (explore, mine_until, gather, go_to, follow, join, queue...) and every go_to, go_near, dig_to and dig_hold obeys it unless the script or call gives its own bounds (which are laid over the default field by field; bounds:null or 'none' on a script drops the default for that script). Scripts stop at the bounds and say which one; go_to refuses a route much longer than the straight line (default 3 x + 40 tiles) or one that leaves the bounds. With no arguments it shows your bounds. clear:true removes them.",
				Schema = Schema(("box", "object", "{x_min, x_max, y_min, y_max} in tiles, any subset", false), ("max_distance", "number", "tiles from the point given by from", false), ("from", "any", "\"start\" (default), \"home\", [x, y], or a person's name", false), ("avoid_biomes", "string[]", "never go into these biomes: corruption, crimson, hallow, jungle, snow, desert, mushroom, dungeon, ocean, underworld, sky", false), ("allow_biomes", "string[]", "only these biomes (forest, caves, jungle...)", false),
					("max_depth", "integer", "tiles below the row where the script started", false), ("max_drop", "integer", "tallest fall in tiles a route or dig may take", false), ("max_path_ratio", "number", "a walk's route may be at most this x the straight distance + path_slack (default 3; 0 = no cap)", false), ("path_slack", "integer", "extra tiles of route allowed (default 40)", false), ("clear", "boolean", "remove the default bounds first", false)),
				Run = (a, j) =>
				{
					if (j.Properties().All(p => p.Value.Type == JTokenType.Null)) return new JObject { ["bounds"] = a.Bounds == null ? new JObject() : a.Bounds.Describe(), ["note"] = a.Bounds == null || a.Bounds.Empty ? "no default bounds; the path cap (3 x straight + 40 tiles) still applies to walks" : "every script and long walk obeys these unless it carries its own bounds" };
					bool clear = (bool?)j["clear"] ?? false; var nb = Bounds.Parse(j, "set_bounds");
					var merged = Bounds.Merge(a.Bounds, nb, clear);
					a.Bounds = merged.Empty && merged.PathRatio == null && merged.PathSlack == null ? null : merged;
					return new JObject { ["bounds"] = (a.Bounds ?? new Bounds()).Describe(), ["note"] = a.Bounds == null ? "bounds cleared" : "every script and long walk now obeys these unless it carries its own bounds" };
				} });
			Add(new Spec { Name = "resume", Desc = "Let the world run again after a freeze-frame event (any action also does).", Schema = Schema(), Run = (a, j) => { AgentWorldDriver.AgentAnswered(a); return new JObject { ["world_paused"] = AgentWorldDriver.Paused }; } });
			Add(new Spec { Name = "housing_query", Answers = false, Desc = "The housing query: is the room at (x,y) a valid house for a townsperson, and if not, what is missing. With no x and y it asks about the tile you stand in. Only for a spot on your screen.", Schema = Schema(("x", "integer", "the tile to ask about (default: the tile you stand in)", false), ("y", "integer", "the tile to ask about (default: the tile you stand in)", false)), Run = Housing });
			Add(new Spec { Name = "notes", Answers = false, Desc = "Your own notes, kept across deaths and context resets. With 'set' replaces them, with 'append' adds a line; always returns them.", Schema = Schema(("set", "string", "", false), ("append", "string", "", false)), Run = Notes });
			Add(new Spec { Name = "emote", Desc = "Show an emote bubble over your levy, the same bubbles town NPCs use; everyone near sees it. A way to react without words: excitement, a laugh, annoyance, surprise, a heart. name: happy, laugh, sad, cry, angry, surprised, !, ?, heart, skull, sleep, kiss, wink, fear, confused, silly and the rest of the game's emote names (a wrong name lists them all).", Schema = Schema(("name", "string", "which emote", true)), Run = (a, j) => AgentEmote.Show(a, StrArg(j, "name")) });
			Add(new Spec { Name = "feedback", Answers = false, Desc = "Write to the players and the builders, kept with the time in a file they read. Answer a check_in here (what you want to do next and why, anything bugging you in the game or your tools), and use it for a bug, a missing tool or an idea at any time. kind: answer (default), bug, idea or note.", Schema = Schema(("text", "string", "what to tell them", true), ("kind", "string", "answer | bug | idea | note", false)), Run = (a, j) => AgentFeedback.Write(a, StrArg(j, "text"), StrArg(j, "kind")) });
			Add(new Spec { Name = "body_actions", Answers = false, Desc = "Lists every body action (body_* tools) with its parameters.", Schema = Schema(), Run = (a, j) => new JArray(BodyMethods(a).Select(m => m.Name)) });
			foreach (var m in BodyMethods(null)) Add(BodySpec(m));
			Add(new Spec { Name = "body_craft", Desc = "Craft at the stations within reach (4 tiles across, 3 up or down), from the bag and the open chest, as the crafting menu does. When the station is placed within 60 tiles but out of reach, the body walks to it and then crafts (the call returns at once; the result shows in status and script_status); when none is placed it tells you which one to place from the bag. Give item (a name such as 'Wood Wall'; a unique part of a name is enough) or recipe_index from the recipes tool. When several recipes make the item, the first craftable one is used and the others are named. Body action: starts now and finishes at once with the result.", Schema = Schema(("item", "string", "item name, e.g. 'Wood Wall' or 'Wooden Door'", false), ("recipe_index", "integer", "a recipe index from the recipes tool", false), ("times", "integer", "how many times to craft (default 1)", false)),
				Run = (a, j) =>
				{
					var ov = OverrideQueue(a, "body_craft");
					var r = CraftStep(a, j);
					var res = new JObject { ["ok"] = r?.Ok ?? false, ["reason"] = r?.Reason ?? "null" };
					if (ov != null) res["overrode_queue"] = ov;
					return res;
				} });
			Add(new Spec { Name = "queue", Desc = "Run your own list of body actions in order, the way a player presses keys: walk, hold, jump, wait, select, face, use_item, place, mine, go_to, craft, dig_hold, drop, give and every other body_* name without the prefix. Each step is {action, ...that action's arguments}, for example {action:'walk', tiles:-1}, {action:'place', tile:[3148,402], item:'Rope'}, {action:'face', tile:[3160,400]}, {action:'use_item'}, {action:'hold', direction:'right', ticks:120, jump:true} (climbs a ledge), {action:'dig_hold', direction:'right', seconds:20}. A step may carry 'if' (skipped when false) and 'until' (repeated until true, at most 'max' runs), for example {action:'hold', direction:'right', ticks:10, until:'x == 3150'}. The queue stops at the first refusal with that step's reason and returns the steps that did not run; script_status shows it and cancel_script stops it, and so does any body_* call you make by hand. run_script does routine work best; use queue for exact moves, or run a routine you saved with routine_save: queue {routine, args}.", Schema = Schema(("steps", "object[]", "the steps, in order (at most 400). Conditions for if and until: " + Cond.Vocabulary, false), ("routine", "string", "the name of a routine you saved, instead of steps", false), ("args", "object", "values for the routine's $parameters", false), ("stop", "object", "stop conditions, as for run_script", false)), Run = (a, j) =>
				{
					string rname = StrArg(j, "routine");
					JArray steps;
					if (rname != null)
					{
						if (j["steps"] != null) throw new ArgumentException("give steps or routine, not both");
						var all = Routines.LoadAll(a);
						var rt = all[rname] as JObject ?? throw new ArgumentException($"you have no routine '{rname}'" + (all.Count == 0 ? "; save one with routine_save" : "; your routines: " + string.Join(", ", all.Properties().Select(x => x.Name))));
						steps = Routines.Fill(rname, (JArray)rt["steps"], j["args"] as JObject);
					}
					else steps = j["steps"] as JArray ?? throw new ArgumentException("queue needs steps (a list of {action, ...arguments}) or routine (the name of one you saved)");
					var qa = new JObject { ["steps"] = steps, ["routine"] = rname }; if (j.Property("bounds") != null) qa["bounds"] = j["bounds"];
					var r = ScriptEngine.Start(a, "queue", qa, j["stop"] as JObject);
					return r.Describe();
				} });
			Add(new Spec { Name = "routine_save", Desc = "Save a list of queue steps under a name, to run again with queue {routine, args}. Routines are your own and are kept for later runs. Write $name where a value changes between runs, for example tile:['$x','$y'] or '$y-1' for one tile up. A whole number can be added or taken off a parameter ($x+1, $y-2) or another parameter ($a+$b), also inside a longer text such as if: 'tile($x+1,$y) != air'. The steps and their if and until are as in queue.", Schema = Schema(("name", "string", "letters, digits, _ or -, such as rope_column", true), ("steps", "object[]", "the steps, as for queue", true), ("note", "string", "what it does", false)), Run = (a, j) =>
				{
					string name = Routines.CleanName(StrArg(j, "name"));
					var steps = j["steps"] as JArray ?? throw new ArgumentException("routine_save needs steps: a list of {action, ...arguments}");
					if (steps.Count == 0 || steps.Count > QueueScript.MaxSteps) throw new ArgumentException($"a routine holds 1 to {QueueScript.MaxSteps} steps");
					for (int i = 0; i < steps.Count; i++) { if (!(steps[i] is JObject so)) throw new ArgumentException($"step {i + 1}: must be an object like {{\"action\":\"walk\",\"tiles\":1}}"); ParseStep(a, so, i + 1, true); }
					bool had = Routines.LoadAll(a)[name] != null;
					Routines.Save(a, name, steps, StrArg(j, "note"));
					return new JObject { ["saved"] = name, ["replaced"] = had, ["steps"] = steps.Count, ["params"] = new JArray(Routines.ParamsOf(steps)) };
				} });
			Add(new Spec { Name = "routines", Answers = false, Desc = "Your saved routines with the steps and the $parameters each takes. delete removes one.", Schema = Schema(("delete", "string", "the name of a routine to remove", false)), Run = (a, j) =>
				{
					string del = StrArg(j, "delete");
					if (del != null && !Routines.Delete(a, del)) throw new ArgumentException($"you have no routine '{del}'");
					var o = new JObject();
					foreach (var pr in Routines.LoadAll(a).Properties()) o[pr.Name] = new JObject { ["params"] = pr.Value["params"], ["note"] = pr.Value["note"], ["steps"] = pr.Value["steps"] };
					return new JObject { ["routines"] = o, ["deleted"] = del };
				} });
			return _specs = d;
		}

		public static JArray Describe(Agent a)
		{
			var arr = new JArray();
			foreach (var s in Specs().Values) arr.Add(new JObject { ["name"] = s.Name, ["description"] = s.Desc, ["input_schema"] = s.Schema });
			// actions only this body has (an IAgent* interface beyond IAgentBody)
			foreach (var m in BodyMethods(a)) if (!_specs.ContainsKey("body_" + Snake(m.Name))) { var s = BodySpec(m); arr.Add(new JObject { ["name"] = s.Name, ["description"] = s.Desc, ["input_schema"] = s.Schema }); }
			return arr;
		}

		public static async Task<JObject> Call(Agent a, string tool, JObject args)
		{
			a.LastCallUtc = DateTime.UtcNow;
			var specs = Specs();
			if (!specs.TryGetValue(tool, out var s))
			{
				var m = BodyMethods(a).FirstOrDefault(x => "body_" + Snake(x.Name) == tool);
				if (m == null) { bool alias = specs.ContainsKey("body_" + tool) || BodyMethods(a).Any(x => "body_" + Snake(x.Name) == "body_" + tool); return AgentHttpServer.Err("unknown tool '" + tool + "'" + (alias ? "; did you mean 'body_" + tool + "'?" : "; body_actions lists every body_* tool")); }
				s = BodySpec(m);
			}
			long t0 = Stopwatch.GetTimestamp();
			object res;
			try
			{
				if (s.RunAsync != null) res = await s.RunAsync(a, args);
				else if (!s.MainThread) res = s.Run(a, args);
				else
				{
					if (!await AgentSp.WaitWhilePlayerPaused(s.Answers)) return AgentHttpServer.Err("the game is paused by the player; nothing moves until they unpause. Call again in a moment (status and look still work).");
					var task = MainThread.Post(() => { if (s.Answers) AgentWorldDriver.AgentAnswered(a); return s.Run(a, args); });
					if (await Task.WhenAny(task, Task.Delay(15000)) != task) return AgentHttpServer.Err("the game did not answer in 15 s (server busy or stopped)");
					res = await task;
				}
			}
			catch (ArgumentException e) { return AgentHttpServer.Err(e.Message); }
			catch (Exception e) { return AgentHttpServer.Err(AgentHttpServer.Plain(e)); }
			double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
			var reply = new JObject { ["ok"] = true, ["result"] = res is JToken jt ? jt : res == null ? JValue.CreateNull() : JToken.FromObject(res) };
			if (tool != "wait_for_event" && tool != "status" && tool != "look" && tool != "read_chat") { AgentRunRecorder.Decision(a, tool, args, reply); AgentMission.NoteCall(a, tool, args); }
			reply["ms"] = Math.Round(ms, 2);
			return reply;
		}

		// ------------------------------------------------------------------------------------------------ tools
		private static object Look(Agent a, JObject j)
		{
			string what = ((string)j["what"] ?? "screen").ToLowerInvariant();
			if (what == "minimap") return new JObject { ["minimap"] = string.Join("\n", StatusBuilder.Minimap(a)), ["legend"] = "@ you, # block, = platform, ~ water, ! lava, ' ' open, ? unexplored, e enemy, a ally; 2 tiles per character" };
			if (what == "map") return new JObject { ["map"] = string.Join("\n", a.Explored.Coarse(a.Position, team: ExploredMap.Team)), ["legend"] = "# explored by you, + explored by a teammate (an agent or a human player), . unexplored, @ you; the whole world, west on the left", ["explored_pct"] = Math.Round(a.Explored.Percent, 2), ["team_explored_pct"] = Math.Round(ExploredMap.Team.Percent, 2) };
			if (what == "inventory")
			{
				var b = a.Body; var bag = b?.Bag ?? new Item[0];
				return new JObject { ["bag"] = new JArray(bag.Select((it, i) => StatusBuilder.Empty(it) ? null : $"{i}: {it.Name}{(it.stack > 1 ? " x" + it.stack : "")}").Where(x => x != null)), ["armor"] = new JArray((b?.Armor ?? new Item[0]).Select((it, i) => StatusBuilder.Empty(it) ? null : $"{i}: {it.Name}").Where(x => x != null)), ["coins"] = StatusBuilder.CoinStr(b?.Coins ?? 0) };
			}
			if ((j["x"] == null) != (j["y"] == null)) throw new ArgumentException("look: give both x and y, or neither (then the view is centred on you)");
			foreach (var k in new[] { "x", "y", "w", "h", "px" }) if (j[k] != null && j[k].Type != JTokenType.Integer && !(j[k].Type == JTokenType.Float && Math.Abs((double)j[k] - Math.Round((double)j[k])) < 1e-9)) throw new ArgumentException($"look: {k} must be a whole number, got {j[k]}");
			var res = LookGrid.Render(a, (int?)j["x"], (int?)j["y"], (int?)j["w"], (int?)j["h"], (int?)j["px"], (bool?)j["grid"] ?? true);
			if (res == null) return new JObject { ["error"] = "no view yet" };
			var o = res.Meta; o["png_base64"] = Convert.ToBase64String(res.Png);
			return o;
		}

		private static object Say(Agent a, JObject j)
		{
			string t = ((string)j["text"] ?? "").Replace('\n', ' ').Trim(); if (t.Length == 0) throw new ArgumentException("say: empty text");
			if (t.Length > 300) t = t.Substring(0, 300);
			// the chat line: the agent's name in its own colour, the words plain white. No body gate: a dead agent still speaks (its levy shows no bubble until it is back).
			AgentWorldDriver.SayingAs = a; AgentWorldDriver.SayingPlain = t;
			try { AgentSp.Broadcast(NetworkText.FromLiteral(AgentChat.Line(a, t)), Color.White); }
			finally { AgentWorldDriver.SayingAs = null; AgentWorldDriver.SayingPlain = null; }
			bool bubble = AgentChat.Bubble(a, t);
			AgentVoice.Record(a, t);
			return new JObject { ["said"] = t, ["bubble"] = bubble };
		}

		private static object ReadChat(Agent a, JObject j)
		{
			lock (AgentWorldDriver.Chat)
			{
				var c = AgentWorldDriver.Chat; int last = (int?)j["last"] ?? 0;
				int from = last > 0 ? Math.Max(0, c.Count - last) : Math.Min(a.ChatCursor, c.Count);
				var lines = new JArray(c.Skip(from).Select(x => x.Text));
				a.ChatCursor = c.Count;
				return new JObject { ["lines"] = lines };
			}
		}

		/// <summary>Applies tactics; returns a note (null when nothing to say). Maps onto Levy's per-levy orders where they exist; the rest are kept for scripts.</summary>
		private static bool TryF(string w, out float t) => AgentTactics.TryRange(w, out t);
		public static string ApplyTactics(Agent a, JObject j)
		{
			var notes = new List<string>();
			foreach (var p in j.Properties()) a.Tactics[p.Name] = p.Value.Type == JTokenType.String ? (string)p.Value : p.Value.ToString(Newtonsoft.Json.Formatting.None);
			var rec = a.Record;
			if (rec != null)
			{
				// Levy supplies the combat AI; the agent chooses how much of it runs. off / passive: the body never attacks or chases by itself (only the agent's own item use fights). defensive / normal: it fights what comes within reach and stays put.
				// aggressive: it also hunts enemies it finds (search and destroy). No Levy order (follow, hop, rally, banner) ever applies to an agent body.
				if (j["stance"] != null)
				{
					string s = ((string)j["stance"]).ToLowerInvariant(); bool off = s == "passive" || s == "off";
					rec.HoldFire = off;
					if (off || s == "defensive" || s == "normal") rec.Order = SoldierOrder.Hold;
					if (s == "aggressive") rec.Order = SoldierOrder.SearchDestroy;
					if (off) notes.Add("stance " + s + ": Levy's combat AI is off for this body (no auto-engage, no chase); your own item use still fights");
				}
				if (j["order"] != null)
				{
					string o = ((string)j["order"]).ToLowerInvariant();
					rec.Order = o switch { "free" => SoldierOrder.FreeRein, "search" => SoldierOrder.SearchDestroy, _ => SoldierOrder.Hold };
					if (o == "follow") notes.Add("order follow: Levy's follow does not apply to an agent body (it moves only by your actions): the body holds; use run_script follow to walk behind a player");
				}
				if (j["spread"] != null) { rec.SpreadOut = (bool)j["spread"]; rec.CloseUp = !rec.SpreadOut; }
				if (rec.Order == SoldierOrder.Hold) { var n = a.Npc; if (n != null) rec.HoldPos = n.Bottom; }
			}
			else notes.Add("no levy record: tactics stored only");
			var par = a.Body as IAgentParity;
			if (j["range"] != null) { if (par == null) notes.Add("range: no body"); else { var r = par.KeepRange(TryF((string)j["range"], out float rt) ? rt : -1f); notes.Add("range: " + r.Reason); } }
			if (j["kite"] != null) { if (par == null) notes.Add("kite: no body"); else notes.Add("kite: " + par.Kite((string)j["kite"]).Reason); }
			if (j["focus"] != null)
			{
				string f = ((string)j["focus"] ?? "").Trim();
				if (par == null) notes.Add("focus: no body");
				else if (f == "" || f == "none" || f == "-1") notes.Add("focus: " + par.Focus(-1, 0).Reason);
				else if (int.TryParse(f, out int fi)) notes.Add("focus: " + par.Focus(fi, 0).Reason);
				else { int ty = 0; for (int t = 1; t < NPCLoader.NPCCount && ty == 0; t++) if (string.Equals(Lang.GetNPCNameValue(t), f, StringComparison.OrdinalIgnoreCase)) ty = t; notes.Add("focus: " + (ty == 0 ? "no enemy type named '" + f + "'" : par.Focus(-1, ty).Reason)); }
			}
			if (j["weapon"] != null || j["ammo"] != null) { if (par == null) notes.Add("weapon: no body"); else notes.Add("weapon: " + par.FightWith((int?)j["weapon"] ?? -1, (int?)j["ammo"] ?? -1).Reason); }
			if (j["potions"] != null) { var pr = Scripts.PotionRules.Parse(j["potions"].Type == JTokenType.String ? (string)j["potions"] : j["potions"].ToString(Newtonsoft.Json.Formatting.None)); notes.Add(pr.Count == 0 ? (Scripts.PotionRules.LastError ?? "potions: no rule") : "potions: " + string.Join("; ", pr.Select(x => x.ToString())) + (Scripts.PotionRules.LastError != null ? " (" + Scripts.PotionRules.LastError + ")" : "")); }
			return notes.Count > 0 ? string.Join("; ", notes) : null;
		}

		private static object RunScript(Agent a, JObject j)
		{
			string name = (string)j["name"] ?? throw new ArgumentException("run_script needs a name");
			var r = ScriptEngine.Start(a, name, j["args"] as JObject, j["stop"] as JObject);
			return r.Describe();
		}

		private static async Task<object> Wait(Agent a, JObject j)
		{
			double t = Math.Clamp((double?)j["timeout_s"] ?? 30, 0, MaxWaitS);
			HashSet<string> kinds = j["kinds"] is JArray k ? ExpandKinds(k.Select(x => (string)x)) : a.WakeOn;
			var evs = await AgentRegistry.WaitAsync(a, (int)(t * 1000), kinds);
			return new JObject { ["events"] = new JArray(evs.Select(e => e.ToJson())), ["world_paused"] = AgentWorldDriver.WorldHeld, ["tick"] = Main.GameUpdateCount };
		}

		private static object Housing(Agent a, JObject j)
		{
			if ((j["x"] == null) != (j["y"] == null)) throw new ArgumentException("housing_query: give both x and y, or neither (then it asks about the tile you stand in)");
			int x, y;
			if (j["x"] == null)
			{
				var p = a.Position ?? throw new ArgumentException("housing_query: this agent has no body to stand in a room; give x and y");
				x = (int)(p.X / 16f); y = (int)(p.Y / 16f);
			}
			else { x = (int)j["x"]; y = (int)j["y"]; }
			if (a.View == null || !a.View.Rect.Contains(x, y)) throw new ArgumentException("housing_query: that spot is not on your screen");
			bool valid = BuildScript.HousingValid(x, y);
			var res = new JObject { ["valid"] = valid, ["housing"] = BuildScript.HousingQuery(x, y) };
			if (valid)
			{
				var homeless = new List<string>();
				for (int i = 0; i < Main.maxNPCs; i++) { var n = Main.npc[i]; if (n.active && n.townNPC && n.homeless) homeless.Add($"{n.GivenOrTypeName} (npc_index {i})"); }
				res["next"] = homeless.Count > 0 ? $"valid house: move a townsperson in with body_assign_room npc_index=<{string.Join(", ", homeless.Take(6))}> tile=[{x},{y}]" : $"valid house: when a townsperson is in the world without a home, body_assign_room npc_index=<its index> tile=[{x},{y}] moves it in";
			}
			return res;
		}

		private static object Notes(Agent a, JObject j)
		{
			string path = AgentRunRecorder.NotesPath(a);
			string cur = System.IO.File.Exists(path) ? System.IO.File.ReadAllText(path) : "";
			if (j["set"] != null) cur = (string)j["set"];
			if (j["append"] != null) cur = (cur.Length > 0 && !cur.EndsWith("\n") ? cur + "\n" : cur) + (string)j["append"];
			if (cur.Length > 20000) cur = cur.Substring(cur.Length - 20000);
			if (j["set"] != null || j["append"] != null) { System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)); System.IO.File.WriteAllText(path, cur); }
			return new JObject { ["notes"] = cur };
		}

		// ------------------------------------------------------------------------------------------------ steps (the queue's way into the same actions)
		/// <summary>A body_* call made by hand while a queue runs takes the body: the queue is cancelled (it says at which step and how many did not run) and the call goes on. Null when no queue was running.</summary>
		private static JObject OverrideQueue(Agent a, string by)
		{
			if (!(a.Script is QueueScript q) || q.Finished) return null;
			var d = new JObject { ["cancelled_at_step"] = q.StepNo, ["of"] = q.Total, ["steps_not_run"] = Math.Max(0, q.Total - q.StepNo + 1), ["note"] = $"your queue was cancelled by {by}; routine work runs best as a script or queue, so start it again when the call is done" };
			ScriptEngine.Cancel(a, $"overridden by your own {by} at step {q.StepNo} of {q.Total}");
			return d;
		}

		/// <summary>The craft action by item name or recipe index (the body_craft tool and the queue's craft step).</summary>
		internal static AgentActionResult CraftStep(Agent a, JObject j)
		{
			var body = a.Body ?? throw new ArgumentException("no body attached to this agent");
			int times = Math.Max(1, (int?)j["times"] ?? 1);
			var ri = j["recipe_index"] ?? j["recipeIndex"] ?? j["recipe"];
			string item = StrArg(j, "item");
			if (item == null && ri != null && ri.Type == JTokenType.String && !int.TryParse((string)ri, out _)) item = (string)ri;
			if (item != null) return body is AgentBody ab ? RecipeBook.CraftItem(ab, item, times) : AgentActionResult.Fail("this body cannot craft by name; give recipe_index");
			if (ri != null) { if (ri.Type == JTokenType.Boolean) throw new ArgumentException("recipe_index must be a number, got " + ri); return body.Craft((int)ri, times); }
			throw new ArgumentException("craft needs item (a name) or recipe_index; the recipes tool lists what you can craft");
		}

		/// <summary>One parsed queue step: a body action with its arguments converted, ready to invoke on the body.</summary>
		internal sealed class BodyStep
		{
			public string Action; public JObject Raw; public MethodInfo Method; public object[] Values; public Cond If, Until; public int Max = 200;
			public string Describe() => Raw.ToString(Newtonsoft.Json.Formatting.None);
		}

		/// <summary>Parses {action, ...args} against the body's actions (the same methods, names and argument conversions as the body_* tools). Throws ArgumentException naming the step and what is wrong.</summary>
		internal static BodyStep ParseStep(Agent a, JObject step, int no, bool check = false)
		{
			string pre = $"queue step {no}: ";
			string act = StrArg(step, "action") ?? throw new ArgumentException(pre + "needs an action (a body_* name without the prefix, e.g. place, mine, go_to, craft)");
			act = act.Trim().ToLowerInvariant(); if (act.StartsWith("body_")) act = act.Substring(5);
			var st = new BodyStep { Action = act, Raw = step };
			if (step["max"] != null) { if (step["max"].Type != JTokenType.Integer && !(check && step["max"].ToString().Contains("$"))) throw new ArgumentException(pre + "max must be a whole number of runs"); if (step["max"].Type == JTokenType.Integer) st.Max = Math.Clamp((int)step["max"], 1, 2000); }
			foreach (var gk in new[] { "if", "until" })
			{
				var gt = step[gk]; if (gt == null) continue;
				if (gt.Type != JTokenType.String) throw new ArgumentException(pre + $"{gk} must be a condition in text, such as 'hp < 40%'. {Cond.Vocabulary}");
				string gs = (string)gt; if (check && gs.Contains("$")) continue;
				var cd = Cond.Parse(gs, pre + gk); if (gk == "if") st.If = cd; else st.Until = cd;
			}
			if (act == "craft")
			{
				foreach (var prop in step.Properties()) if (prop.Name != "action" && prop.Name != "item" && prop.Name != "recipe_index" && prop.Name != "recipeIndex" && prop.Name != "recipe" && prop.Name != "times" && prop.Name != "if" && prop.Name != "until" && prop.Name != "max") throw new ArgumentException(pre + $"craft has no argument '{prop.Name}'; it takes: item, recipe_index, times (and if, until, max)");
				if (step["item"] == null && step["recipe_index"] == null && step["recipeIndex"] == null && step["recipe"] == null) throw new ArgumentException(pre + "craft needs item (a name) or recipe_index");
				return st;
			}
			var m = BodyMethods(a).FirstOrDefault(x => Snake(x.Name) == act);
			if (m == null) throw new ArgumentException(pre + $"no body action '{act}'; body_actions lists them (place, mine, go_to, go_near, dig_to, dig_hold, bridge_to, use_item, equip, drop, give, craft...)");
			var ps = m.GetParameters();
			var allowed = new HashSet<string> { "action", "if", "until", "max" }; foreach (var p in ps) { allowed.Add(Snake(p.Name)); allowed.Add(p.Name); }
			var points = ps.Where(p => (Nullable.GetUnderlyingType(p.ParameterType) ?? p.ParameterType) == typeof(Point)).ToList();
			bool hasItemType = ps.Any(p => p.Name == "itemType");
			if (points.Count == 1) { allowed.Add("x"); allowed.Add("y"); }
			if (hasItemType) allowed.Add("item");
			foreach (var prop in step.Properties()) if (!allowed.Contains(prop.Name)) throw new ArgumentException(pre + $"{act} has no argument '{prop.Name}'; it takes: {string.Join(", ", ps.Select(p => Snake(p.Name)))}" + (hasItemType ? " (or item, a name)" : ""));
			var vals = new object[ps.Length];
			for (int i = 0; i < ps.Length; i++)
			{
				var p = ps[i]; JToken v = step[Snake(p.Name)] ?? step[p.Name];
				if (v == null && points.Count == 1 && points[0] == p && step["x"] != null && step["y"] != null) v = new JArray(step["x"], step["y"]);
				if (p.Name == "itemType" && v == null && step["item"] != null) v = step["item"];
				if (check && v != null && v.ToString().Contains("$")) continue; // a routine's parameter: filled when it runs
				try { vals[i] = ConvertArg(p, v, a); } catch (ArgumentException e) { throw new ArgumentException(pre + act + ": " + e.Message); }
			}
			st.Method = m; st.Values = vals;
			return st;
		}

		/// <summary>Starts one parsed step on the agent's body, through the same call the body_* tool makes.</summary>
		internal static AgentActionResult RunStep(Agent a, BodyStep st)
		{
			if (st.Action == "craft") return CraftStep(a, st.Raw);
			var body = a.Body ?? throw new ArgumentException("no body attached to this agent");
			if (!st.Method.DeclaringType.IsInstanceOfType(body)) return AgentActionResult.Fail("this body has no " + st.Method.Name);
			if (body is AgentBody hb) hb.HandCall = true;
			try { return (AgentActionResult)st.Method.Invoke(body, st.Values); }
			finally { if (body is AgentBody hb2) hb2.HandCall = false; }
		}

		// ------------------------------------------------------------------------------------------------ generic body pass-through
		/// <summary>The body's actions: methods returning AgentActionResult on IAgentBody, on any other IAgent* interface the body (if given) implements, and public ones on its class.</summary>
		public static List<MethodInfo> BodyMethods(Agent a)
		{
			var types = new List<Type> { typeof(IAgentBody) };
			var b = a?.Body;
			if (b != null) foreach (var it in b.GetType().GetInterfaces()) if (it != typeof(IAgentBody) && it.Name.StartsWith("IAgent") && !types.Contains(it)) types.Add(it);
			var outL = new List<MethodInfo>();
			foreach (var t in types) foreach (var m in t.GetMethods()) if (m.ReturnType == typeof(AgentActionResult) && !m.IsSpecialName && !outL.Any(x => x.Name == m.Name)) outL.Add(m);
			// and every other public action the body's class offers (the body builder's additions: DigTo, BridgeTo, ...)
			if (b != null) foreach (var m in b.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)) if (m.ReturnType == typeof(AgentActionResult) && !m.IsSpecialName && !outL.Any(x => x.Name == m.Name)) outL.Add(m);
			return outL;
		}

		public static string Snake(string s)
		{
			var sb = new System.Text.StringBuilder();
			for (int i = 0; i < s.Length; i++) { if (char.IsUpper(s[i]) && i > 0) sb.Append('_'); sb.Append(char.ToLowerInvariant(s[i])); }
			return sb.ToString();
		}

		private static readonly Dictionary<string, string> BodyDocs = new()
		{
			["GoTo"] = "Go to a tile the way a player gets there: walk, jump, fall, swim, fly and climb ropes. When that cannot reach it, or only by a long way round, the body digs through with the best pickaxe in the bag, builds up with rope, platforms or blocks, and bridges gaps. walk_only true never digs or builds. The answer says what was dug and placed.", ["Mine"] = "Mine a block (or a wall) at a tile, or smash a pot / break a crystal or orb.", ["Place"] = "Place an item from the bag (block, wall, furniture, torch, seed) at a tile.",
			["OpenChest"] = "Open a chest within reach (chest index from status).", ["TakeFromChest"] = "Take count items from a slot of the open chest.", ["PutInChest"] = "Put a bag slot into the open chest.",
			["UseItem"] = "Use the item in a bag slot (potion, summon, mirror, explosive, weapon...), or the slot you selected when bag_slot is left out, aimed at a tile (or the tile you last faced) or at a teammate (agent id).", ["Craft"] = "Craft a recipe (index) a number of times at stations in reach.",
			["Buy"] = "Buy from a town NPC's shop: npc_index from status, shop_slot from the shop tool. The body walks to them first.", ["Sell"] = "Sell a bag slot to a town NPC. The body walks to them first.", ["Equip"] = "Equip a bag slot into an equipment slot (0 head, 1 body, 2 legs, 3-8 accessories, 9 wings, 10-19 vanity, 20 boots, 21-30 dyes; -1 weapon, -2 sidearm, -3 hook, -4 ammo pouch, -9 the right slot for the item).",
			["GoNear"] = "Walk until a tile is within reach.", ["CloseChest"] = "Close the open chest.",
			["DigTo"] = "Walk toward a tile digging a body-sized passage (stairs up, a shaft down) with the best pickaxe in the bag.",
			["BridgeTo"] = "Lay platforms (or the named block item) along the floor row toward a tile across a gap, walking onto each. Starts from where you stand, on the ground.",
			["BuildUp"] = "Climb like a player in a cave or a shaft you dug. With rope in the bag (Rope, Vine Rope, Silk Rope, Web Rope) it hangs rope above itself as it climbs, as rope_up does; where a block stops the rope or the rope runs out, it stands on a platform or block beside the rope and goes on with those. Without rope it steps onto platforms and ledges already there, mines the blocks overhead with the pickaxe in the bag, places a platform over its head where a block or wall holds it (five rows up where the air is open), and jumps up. With blocks and no platforms it pillars: it jumps and puts a block under its feet for every row it clears, or one block at the top of each jump where a wall beside it holds that block. In open air with nothing beside it, platforms pillar the same way. Needs rope, platforms or blocks in the bag (Wood Platform: by hand, 1 wood makes 2). tiles is how far up; item names the platform or block to use. It stops and says what is missing when a player could not go on (no pickaxe, furniture or lava in the way, nothing left to climb with).",
			["ClimbRope"] = "Climb the rope or chain at your body: negative tiles up, positive down. To hang rope and climb it in one go, use rope_up.",
			["Inventory"] = "Bag housekeeping. op: trash | favorite | unfavorite (bag_slot), sort, quickstack, depositall, loadout (0-2 in bag_slot).",
			["MoveSlot"] = "Swap two bag slots.", ["SetSpawn"] = "Set your bed spawn at a bed tile (the bed must be in valid housing).",
			["Service"] = "A paid town NPC service at the game's own price. service: heal (Nurse: your wounds and the debuffs she can treat) | reforge (Goblin Tinkerer, the bag slot to reforge).",
			["Interact"] = "Right-click a tile as a player does (open a door, pull a lever, use a buff station or a mod tile).",
			["HousingQuery"] = "The housing query on the room around a tile: valid housing, or what is missing.",
		};

		private static Spec BodySpec(MethodInfo m)
		{
			var ps = m.GetParameters();
			var schema = Schema(ps.Select(p => (Snake(p.Name), p.Name == "itemType" ? "item" : ParamType(p.ParameterType), ParamDoc(p), !p.HasDefaultValue && Nullable.GetUnderlyingType(p.ParameterType) == null)).ToArray());
			bool leash = BoundsTools.Contains(m.Name);
			if (leash) ((JObject)schema["properties"])["bounds"] = new JObject { ["type"] = "object", ["description"] = "optional leash for this action (box, max_distance + from, avoid_biomes, allow_biomes, max_depth, max_drop, max_path_ratio, path_slack): it overrides your set_bounds default for this call; an action that would leave it stops and says why" };
			return new Spec
			{
				Name = "body_" + Snake(m.Name),
				Desc = (BodyDocs.TryGetValue(m.Name, out var d) ? d + " " : m.GetCustomAttribute<AgentDocAttribute>() is AgentDocAttribute ad ? ad.Text + " " : "") + "Body action: starts now and runs over ticks; the body's status shows 'busy' and then the last result, and the end of every such action is an action_done or action_failed event (wait_for_event) that says what happened or why not.",
				Schema = schema,
				Run = (a, j) =>
				{
					var body = a.Body ?? throw new ArgumentException("no body attached to this agent");
					var target = m.DeclaringType.IsInstanceOfType(body) ? body : throw new ArgumentException("this body has no " + m.Name);
					var vals = ps.Select(p => ConvertArg(p, j[Snake(p.Name)] ?? j[p.Name] ?? (p.Name == "itemType" ? j["item"] : null), a)).ToArray();
					var ov = OverrideQueue(a, "body_" + Snake(m.Name)); // a hand-started action takes the body from a running queue
					if (leash && j["bounds"] != null) { var bt = j["bounds"]; bool bc = bt.Type == JTokenType.Null || bt.Type == JTokenType.String && ((string)bt).Trim() is "none" or "off"; a.CallBounds = Bounds.Merge(a.Bounds, bc ? null : Bounds.Parse(bt, "bounds"), bc).Bind(a); a.CallBoundsTick = Main.GameUpdateCount; }
					if (body is AgentBody hb) hb.HandCall = true;
					if (body is AgentBody tb) { tb.ToolNext = true; tb.ToolName = "body_" + Snake(m.Name); } // its end is announced as an action_done / action_failed event
					AgentActionResult r;
					try { r = (AgentActionResult)m.Invoke(target, vals); }
					finally { if (body is AgentBody tb2) { tb2.ToolNext = false; tb2.HandCall = false; } }
					var res = new JObject { ["ok"] = r?.Ok ?? false, ["reason"] = r?.Reason ?? "null" };
					if (ov != null) res["overrode_queue"] = ov;
					return res;
				},
			};
		}
		/// <summary>Body actions that take an optional "bounds" (the long movements).</summary>
		private static readonly HashSet<string> BoundsTools = new() { "GoTo", "GoNear", "DigTo", "DigHold", "BridgeTo", "BuildUp", "RopeUp" };
		private static string ParamType(Type t)
		{
			t = Nullable.GetUnderlyingType(t) ?? t;
			if (t == typeof(Point) || t == typeof(Vector2)) return "point";
			if (t == typeof(int) || t == typeof(long) || t == typeof(short)) return "integer";
			if (t == typeof(float) || t == typeof(double)) return "number";
			if (t == typeof(bool)) return "boolean";
			if (t == typeof(string)) return "string";
			return "any";
		}
		private static string ParamDoc(ParameterInfo p)
		{
			if (p.GetCustomAttribute<AgentParamAttribute>() is AgentParamAttribute pa) return pa.Text + (Nullable.GetUnderlyingType(p.ParameterType) == typeof(Point) || p.ParameterType == typeof(Point) ? " (tile [x, y])" : "");
			var t = Nullable.GetUnderlyingType(p.ParameterType) ?? p.ParameterType;
			if (t == typeof(Point)) return "tile [x, y]";
			if (t == typeof(Vector2)) return "tile [x, y] (aim point)";
			if (p.Name == "itemType") return "the item: its name (such as 'Stone Block') or a unique part of it, or its id" + (p.HasDefaultValue ? "; leave out for the default" : "");
			if (p.Name == "targetAgentLevyId") return "a teammate's agent id (string) or levy id";
			if (p.Name == "chestIndex") return "0+ a world chest (status lists them), -2 your Piggy Bank, -3 Safe, -4 Defender's Forge, -5 Void Vault (stand at the matching tile)";
			if (p.Name == "op") return "trash | favorite | unfavorite | sort | quickstack | depositall | loadout";
			if (p.Name == "service") return "heal | reforge";
			return p.HasDefaultValue ? "default " + (p.DefaultValue ?? "none") : "";
		}
		private static object ConvertArg(ParameterInfo p, JToken v, Agent agent = null)
		{
			var t = p.ParameterType; var u = Nullable.GetUnderlyingType(t);
			if (v == null || v.Type == JTokenType.Null)
			{
				if (p.HasDefaultValue) return p.DefaultValue;
				if (u != null) return null;
				throw new ArgumentException("missing argument " + Snake(p.Name));
			}
			var tt = u ?? t;
			if (p.Name == "itemType") return ItemArg(agent, v);
			if (p.Name == "targetAgentLevyId" && v.Type == JTokenType.String) { var other = AgentRegistry.ById((string)v); if (other == null) throw new ArgumentException("no agent " + v); return other.LevyId; }
			if (tt == typeof(Point)) { var (x, y) = XY(v); return new Point((int)x, (int)y); }
			if (tt == typeof(Vector2)) { var (x, y) = XY(v); return new Vector2((float)x * 16f + 8f, (float)y * 16f + 8f); }
			string nm = Snake(p.Name);
			bool numeric = tt == typeof(int) || tt == typeof(long) || tt == typeof(short) || tt == typeof(float) || tt == typeof(double);
			if (numeric && v.Type == JTokenType.Boolean) throw new ArgumentException($"{nm} must be a number, got {v.ToString().ToLowerInvariant()}");
			if (tt == typeof(bool) && v.Type == JTokenType.String) { string sv = ((string)v).Trim().ToLowerInvariant(); if (sv == "true") return true; if (sv == "false") return false; throw new ArgumentException($"{nm} must be true or false, got \"{sv}\""); }
			if (tt == typeof(bool) && v.Type != JTokenType.Boolean) throw new ArgumentException($"{nm} must be true or false, got {v}");
			if (tt == typeof(string) && v.Type != JTokenType.String) throw new ArgumentException($"{nm} must be text, got {v.Type.ToString().ToLowerInvariant()} {v}");
			try { return v.ToObject(tt); } catch (Exception) { throw new ArgumentException($"{nm} must be {ParamType(tt)}, got {v}"); }
		}
		/// <summary>An item given by id or by name (or a unique part of one); with several items of one name, the one the agent carries.</summary>
		private static int ItemArg(Agent a, JToken v)
		{
			if (v.Type == JTokenType.Integer) return (int)v;
			if (v.Type != JTokenType.String) throw new ArgumentException($"item must be an item name such as 'Stone Block' (or its id), got {v}");
			var t = RecipeBook.Resolve((string)v, out string why);
			if (t == null || t.Count == 0) throw new ArgumentException(why + "; status lists what your bag holds");
			var bag = a?.Body?.Bag;
			if (t.Count > 1 && bag != null) foreach (int ty in t) if (bag.Any(it => it != null && !it.IsAir && it.type == ty)) return ty;
			return t[0];
		}

		/// <summary>Event kinds from wake_rules / wait_for_event, with the group names interesting and people expanded.</summary>
		public static HashSet<string> ExpandKinds(IEnumerable<string> kinds)
		{
			var set = new HashSet<string>();
			foreach (var k in kinds) { if (k == null) continue; if (k == "interesting") foreach (var x in AgentInteresting.Kinds) set.Add(x); else if (k == "people") foreach (var x in AgentPeople.Kinds) set.Add(x); else set.Add(k); }
			return set;
		}

		private static (double, double) XY(JToken v)
		{
			if (v is JArray a && a.Count >= 2) return ((double)a[0], (double)a[1]);
			if (v is JObject o) return ((double)o["x"], (double)o["y"]);
			if (v.Type == JTokenType.String) { var s = ((string)v).Split(',', ' ', StringSplitOptions.RemoveEmptyEntries); return (double.Parse(s[0]), double.Parse(s[1])); }
			throw new ArgumentException("expected a tile [x, y]");
		}
	}
}
