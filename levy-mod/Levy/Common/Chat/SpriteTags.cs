using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.UI.Chat;

namespace Levy.Common.Chat
{
	/// <summary>Registers the sprite chat tags on a client.</summary>
	public class SpriteTagSystem : ModSystem
	{
		public override void Load()
		{
			if (Main.dedServ) return;
			ChatManager.Register<NpcSpriteTag>(LevyChatTags.NpcTag);
			ChatManager.Register<ProjSpriteTag>(LevyChatTags.ProjTag);
		}
	}

	/// <summary>[npcsprite/TYPE:Name]: the first frame of the NPC at about one line of text, then its name. Hover shows the name.</summary>
	public class NpcSpriteTag : ITagHandler
	{
		public TextSnippet Parse(string text, Color baseColor = default, string options = null)
		{
			int.TryParse(options, out int type);
			return new SpriteSnippet(text, baseColor, false, type);
		}
	}

	/// <summary>[projsprite/TYPE:Name]: the projectile's texture at about one line of text, then its name. Hover shows the name.</summary>
	public class ProjSpriteTag : ITagHandler
	{
		public TextSnippet Parse(string text, Color baseColor = default, string options = null)
		{
			int.TryParse(options, out int type);
			return new SpriteSnippet(text, baseColor, true, type);
		}
	}

	public class SpriteSnippet : TextSnippet
	{
		public const float LinePx = 20f;
		private readonly bool _proj; private readonly int _type; private readonly string _name;

		public SpriteSnippet(string name, Color color, bool proj, int type) : base(name, color) { _name = name; _proj = proj; _type = type; CheckForHover = true; }

		/// <summary>The sprite's texture and source frame, or null when the texture is not loaded (the snippet then shows the plain name).</summary>
		public static bool TryFrame(bool proj, int type, out Texture2D tex, out Rectangle frame)
		{
			tex = null; frame = default;
			try
			{
				if (Main.dedServ || type <= 0) return false;
				if (proj)
				{
					if (type >= TextureAssets.Projectile.Length) return false;
					var a = TextureAssets.Projectile[type]; if (a == null) return false;
					Main.instance.LoadProjectile(type);
					if (!a.IsLoaded) return false;
					tex = a.Value; int frames = Math.Max(1, Main.projFrames[type]);
					frame = new Rectangle(0, 0, tex.Width, tex.Height / frames);
				}
				else
				{
					if (type >= TextureAssets.Npc.Length) return false;
					var a = TextureAssets.Npc[type]; if (a == null) return false;
					Main.instance.LoadNPC(type);
					if (!a.IsLoaded) return false;
					tex = a.Value; int frames = Math.Max(1, Main.npcFrameCount[type]);
					frame = new Rectangle(0, 0, tex.Width, tex.Height / frames);
				}
				return frame.Width > 0 && frame.Height > 0;
			}
			catch (Exception) { tex = null; return false; }
		}

		public override void OnHover() { Main.instance.MouseText(_name); }

		public override bool UniqueDraw(bool justCheckingString, out Vector2 size, SpriteBatch spriteBatch, Vector2 position = default, Color color = default, float scale = 1f)
		{
			var font = FontAssets.MouseText.Value;
			Vector2 text = font.MeasureString(_name) * scale;
			if (!TryFrame(_proj, _type, out Texture2D tex, out Rectangle frame))
			{
				size = text; // plain name
				if (!justCheckingString && (color.R != 0 || color.G != 0 || color.B != 0)) ChatManager.DrawColorCodedStringWithShadow(spriteBatch, font, _name, position, Color, 0f, Vector2.Zero, new Vector2(scale));
				return true;
			}
			float k = LinePx * scale / Math.Max(frame.Width, frame.Height); if (k > 1.5f) k = 1.5f;
			Vector2 icon = new Vector2(frame.Width, frame.Height) * k;
			float gap = 4f * scale;
			size = new Vector2(icon.X + gap + text.X, Math.Max(icon.Y, text.Y));
			if (!justCheckingString && (color.R != 0 || color.G != 0 || color.B != 0))
			{
				spriteBatch.Draw(tex, position + new Vector2(0f, (LinePx * scale - icon.Y) * 0.5f + 2f * scale), frame, Color.White, 0f, Vector2.Zero, k, SpriteEffects.None, 0f);
				ChatManager.DrawColorCodedStringWithShadow(spriteBatch, font, _name, position + new Vector2(icon.X + gap, 0f), Color, 0f, Vector2.Zero, new Vector2(scale));
			}
			return true;
		}

		public override float GetStringLength(DynamicSpriteFont font)
		{
			float text = font.MeasureString(_name).X;
			if (!TryFrame(_proj, _type, out _, out Rectangle frame)) return text;
			float k = Math.Min(1.5f, LinePx / Math.Max(frame.Width, frame.Height));
			return frame.Width * k + 4f + text;
		}
	}
}
