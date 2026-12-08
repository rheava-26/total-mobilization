using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Terraria;
using Levy.Common.Soldiers;
using Levy.Content.NPCs;

namespace Levy.Common.Agents.Body
{
	/// <summary>
	/// The look of an agent levy. An ordinary levy rolls its look at enlistment from the palettes in LevyConstants.Roster (hair style and colour, skin, eyes, shirt, undershirt, pants, shoes: SoldierRecord, saved with the
	/// record and sent to clients with the body); an agent body was made with the record's defaults, so every agent looked the same. An agent now gets the same kind of look, rolled once from a random seeded by its levy id (so
	/// the same levy always gets the same look), or set by the operator with an optional <c>appearance</c> object on spawn_agent / add_agent:
	/// <c>{ "male": bool, "hair": 0..50, "skin_variant": 0..9, "hair_color" | "skin_color" | "eye_color" | "shirt_color" | "undershirt_color" | "pants_color" | "shoe_color": "#rrggbb" or [r,g,b] }</c> (anything left out keeps the rolled value).
	/// Ordinary levies are never touched.
	/// </summary>
	public static class AgentAppearance
	{
		/// <summary>Rolls the look from the levy id: the same id gives the same look on every run.</summary>
		public static void Roll(SoldierRecord r)
		{
			if (r == null) return;
			var rng = new Random(unchecked((r.Id * 7919) ^ 0x5EED1E57));
			r.Male = rng.Next(2) == 0;
			var variants = r.Male ? LevyConstants.MaleSkinVariants : LevyConstants.FemaleSkinVariants;
			r.SkinVariant = variants[rng.Next(variants.Length)];
			r.Hair = rng.Next(0, LevyConstants.HairStyleCount);
			r.HairColor = Pick(rng, LevyConstants.HairPalette); r.SkinColor = Pick(rng, LevyConstants.SkinPalette); r.EyeColor = Pick(rng, LevyConstants.EyePalette);
			r.ShirtColor = Pick(rng, LevyConstants.ShirtPalette); r.UnderShirtColor = Pick(rng, LevyConstants.UnderShirtPalette);
			r.PantsColor = Pick(rng, LevyConstants.PantsPalette); r.ShoeColor = Pick(rng, LevyConstants.ShoePalette);
		}

		private static Color Pick(Random rng, Color[] palette) => palette[rng.Next(palette.Length)];

		/// <summary>True for a record that still has the SoldierRecord defaults (an agent made before looks were rolled): nothing rolled it and the operator never set it.</summary>
		public static bool IsUnrolled(SoldierRecord r)
		{
			var d = new SoldierRecord();
			return r.Male == d.Male && r.Hair == d.Hair && r.SkinVariant == d.SkinVariant && r.HairColor == d.HairColor && r.SkinColor == d.SkinColor && r.EyeColor == d.EyeColor
				&& r.ShirtColor == d.ShirtColor && r.UnderShirtColor == d.UnderShirtColor && r.PantsColor == d.PantsColor && r.ShoeColor == d.ShoeColor;
		}

		/// <summary>
		/// The looks the agents chose for themselves (COOP.md), by agent id: apply one with appearance "a1" on spawn_agent / add_agent, or set_appearance {agent, preset: true}. Hair is a vanilla hair style number (the character creator's
		/// style minus one); the numbers are the nearest styles to what each described and are easy to change with set_appearance. Skin variants: women 4..7 and 9, men 0..3 and 8 (PlayerVariantID).
		/// </summary>
		public static readonly Dictionary<string, JObject> Presets = new(StringComparer.OrdinalIgnoreCase)
		{
			// Pvt. Ada: a woman, short dark auburn bob, an olive-green tunic over a teal shirt, brown trousers, dark boots
			["a1"] = JObject.Parse("{\"male\":false,\"skin_variant\":4,\"hair\":8,\"hair_color\":\"#5a2a1c\",\"skin_color\":\"#e1aa82\",\"eye_color\":\"#3c6e50\",\"shirt_color\":\"#5f6b3a\",\"undershirt_color\":\"#2f8f8a\",\"pants_color\":\"#6b4a2f\",\"shoe_color\":\"#2b2b2b\"}"),
			// Pvt. Montiago: a man, a plain soldier's outfit
			["a2"] = JObject.Parse("{\"male\":true,\"skin_variant\":0,\"hair\":1,\"hair_color\":\"#3a2a1c\",\"skin_color\":\"#e1aa82\",\"eye_color\":\"#69594b\",\"shirt_color\":\"#6f6a58\",\"undershirt_color\":\"#9a9482\",\"pants_color\":\"#54503f\",\"shoe_color\":\"#403224\"}"),
			// Pvt. Calypso: a woman, short practical hair, plain soldier clothes
			["a3"] = JObject.Parse("{\"male\":false,\"skin_variant\":5,\"hair\":11,\"hair_color\":\"#3a2a1c\",\"skin_color\":\"#c88c64\",\"eye_color\":\"#69594b\",\"shirt_color\":\"#6e6a5a\",\"undershirt_color\":\"#8a8672\",\"pants_color\":\"#4f4a40\",\"shoe_color\":\"#3b2f26\"}"),
			// Pvt. Jeremy: a man, a private's uniform in tin and grey
			["a4"] = JObject.Parse("{\"male\":true,\"skin_variant\":1,\"hair\":3,\"hair_color\":\"#6e4628\",\"skin_color\":\"#f09678\",\"eye_color\":\"#466e8c\",\"shirt_color\":\"#8a8f95\",\"undershirt_color\":\"#aab0b5\",\"pants_color\":\"#5f646a\",\"shoe_color\":\"#3a3d40\"}"),
			// Pvt. Sydney: a woman, short hair, an olive and tan soldier's coat
			["a5"] = JObject.Parse("{\"male\":false,\"skin_variant\":6,\"hair\":10,\"hair_color\":\"#96643a\",\"skin_color\":\"#e1aa82\",\"eye_color\":\"#3c6e50\",\"shirt_color\":\"#7a7a4a\",\"undershirt_color\":\"#b59a6a\",\"pants_color\":\"#8c7a55\",\"shoe_color\":\"#4a3a2a\"}"),
		};

		/// <summary>Sets what the operator named on top of the record's look. Throws ArgumentException on a value that is not a look (the admin call answers with the message).</summary>
		public static void Apply(SoldierRecord r, JToken spec)
		{
			if (r == null || spec == null || spec.Type == JTokenType.Null) return;
			if (spec.Type == JTokenType.String)
			{
				string name = (string)spec;
				if (string.Equals(name, "random", StringComparison.OrdinalIgnoreCase)) { Roll(r); return; }
				if (Presets.TryGetValue(name, out var pre)) { Apply(r, pre); return; }
				throw new ArgumentException("appearance \"" + name + "\" is not \"random\" or a preset (" + string.Join(", ", Presets.Keys) + ")");
			}
			if (spec is not JObject o) throw new ArgumentException("appearance must be an object");
			bool? male = (bool?)o["male"];
			if (o["gender"] != null) { string g = ((string)o["gender"] ?? "").ToLowerInvariant(); if (g == "female" || g == "woman" || g == "f") male = false; else if (g == "male" || g == "man" || g == "m") male = true; else throw new ArgumentException("gender is male or female"); }
			if (male.HasValue) r.Male = male.Value;
			if (o["skin_variant"] != null) { int v = (int)o["skin_variant"]; if (v < 0 || v > 9) throw new ArgumentException("skin_variant is 0..9"); r.SkinVariant = v; }
			else if (male.HasValue) { var vs = r.Male ? LevyConstants.MaleSkinVariants : LevyConstants.FemaleSkinVariants; if (Array.IndexOf(vs, r.SkinVariant) < 0) r.SkinVariant = vs[0]; }
			if (o["hair"] != null) { int h = (int)o["hair"]; if (h < 0 || h >= LevyConstants.HairStyleCount) throw new ArgumentException("hair is 0.." + (LevyConstants.HairStyleCount - 1)); r.Hair = h; }
			if (o["hair_color"] != null) r.HairColor = ParseColor(o["hair_color"]);
			if (o["skin_color"] != null) r.SkinColor = ParseColor(o["skin_color"]);
			if (o["eye_color"] != null) r.EyeColor = ParseColor(o["eye_color"]);
			if (o["shirt_color"] != null) r.ShirtColor = ParseColor(o["shirt_color"]);
			if (o["undershirt_color"] != null) r.UnderShirtColor = ParseColor(o["undershirt_color"]);
			if (o["pants_color"] != null) r.PantsColor = ParseColor(o["pants_color"]);
			if (o["shoe_color"] != null) r.ShoeColor = ParseColor(o["shoe_color"]);
		}

		private static Color ParseColor(JToken t)
		{
			if (t is JArray a && a.Count >= 3) return new Color(Math.Clamp((int)a[0], 0, 255), Math.Clamp((int)a[1], 0, 255), Math.Clamp((int)a[2], 0, 255));
			string s = ((string)t ?? "").Trim().TrimStart('#');
			if (s.Length == 6 && int.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out int rgb)) return new Color((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
			throw new ArgumentException("a colour is \"#rrggbb\" or [r,g,b]");
		}

		/// <summary>The look as the status and the admin calls report it.</summary>
		public static JObject Describe(SoldierRecord r) => new JObject
		{
			["male"] = r.Male, ["hair"] = r.Hair, ["skin_variant"] = r.SkinVariant,
			["hair_color"] = Hex(r.HairColor), ["skin_color"] = Hex(r.SkinColor), ["eye_color"] = Hex(r.EyeColor), ["shirt_color"] = Hex(r.ShirtColor),
			["undershirt_color"] = Hex(r.UnderShirtColor), ["pants_color"] = Hex(r.PantsColor), ["shoe_color"] = Hex(r.ShoeColor),
		};

		private static string Hex(Color c) => "#" + c.R.ToString("x2") + c.G.ToString("x2") + c.B.ToString("x2");

		/// <summary>Puts a changed look on a levy that already has a body: the dummy takes it and the clients are sent it with the next body update.</summary>
		public static void Refresh(SoldierRecord r)
		{
			if (r == null || !r.HasBody || r.BodyIndex < 0 || r.BodyIndex >= Main.maxNPCs) return;
			if (Main.npc[r.BodyIndex].ModNPC is SoldierNPC s) { s.ApplyLooks(); s.NPC.netUpdate = true; }
			Systems.RosterSystem.Instance?.SendRosterSnapshot();
		}
	}
}
