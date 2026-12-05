using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using Levy.Common.Soldiers;
using Levy.Common.Systems;
using Levy.Common.UI;
using Levy.Common.Util;
using Levy.Content.Items;
using Levy.Content.NPCs;

namespace Levy.Common.Work
{
	/// <summary>
	/// Client side of the Mining Claim order: marking two corners with the item, the world outline of every claim (shown while the item is held and for a few seconds after a claim is touched),
	/// the rules panel, linking a chest, and putting a levy to work by right-clicking it. Every change goes through <see cref="ClaimSystem"/> (a packet in multiplayer), so the server stays the one that decides.
	/// </summary>
	public sealed class ClaimUI : ModSystem
	{
		private static Point? _corner;
		private static uint _holdTick, _showUntil;
		/// <summary>The claim whose rules the panel shows (and the one a right-clicked levy is sent to).</summary>
		public static int ActiveClaim = -1;
		public static bool LinkingChest;
		private UserInterface _ui; private ClaimPanel _panel;
		public static ClaimUI Instance => ModContent.GetInstance<ClaimUI>();

		public override void PostSetupContent()
		{
			if (Main.dedServ) return;
			_ui = new UserInterface(); _panel = new ClaimPanel(); _panel.Activate();
		}
		public override void Unload() { _ui = null; _panel = null; _corner = null; }
		public override void OnWorldUnload() { _corner = null; ActiveClaim = -1; LinkingChest = false; if (_ui != null) _ui.SetState(null); }

		public static void Holding() { _holdTick = Main.GameUpdateCount; }
		public static bool IsHolding => Main.GameUpdateCount - _holdTick <= 2;

		/// <summary>The item was used by the local player: left marks a corner (or links a chest), right opens a claim, or sends the levy under the cursor to work, or cancels.</summary>
		public static void Use(Player p, bool alt)
		{
			Point t = new Point((int)(Main.MouseWorld.X / 16f), (int)(Main.MouseWorld.Y / 16f));
			_showUntil = Main.GameUpdateCount + 60 * 6;
			if (!alt)
			{
				if (LinkingChest) { LinkChest(t); return; }
				if (_corner == null) { _corner = t; Main.NewText(LevyUtil.T("Work.CornerOne"), new Color(230, 230, 190)); return; }
				var a = _corner.Value; _corner = null;
				ClaimSystem.RequestCreate(a.X, a.Y, t.X, t.Y);
				return;
			}
			// right-click: a levy under the cursor goes to work on the active (or nearest) claim
			var levy = LevyAt(Main.MouseWorld);
			if (levy != null)
			{
				Claim c = ClaimSystem.Get(ActiveClaim) ?? Nearest(Main.MouseWorld);
				if (c == null) { Main.NewText(LevyUtil.T("Work.NoClaims"), new Color(255, 200, 120)); return; }
				if (levy.Order == SoldierOrder.Work && levy.WorkClaim == c.Id) ClaimSystem.RequestAssign(levy, -1);
				else ClaimSystem.RequestAssign(levy, c.Id);
				return;
			}
			if (LinkingChest) { LinkingChest = false; return; }
			var hit = ClaimSystem.At(t.X, t.Y);
			if (hit != null) { Instance?.OpenPanel(hit); return; }
			if (_corner != null) { _corner = null; return; }
			if (Instance?._ui?.CurrentState != null) Instance.ClosePanel();
		}

		/// <summary>The active claim, else the one nearest the local player (the radial's Work button).</summary>
		public static Claim NearestClaimToPlayer() => ClaimSystem.Get(ActiveClaim) ?? Nearest(Main.LocalPlayer.Center);

		private static Claim Nearest(Vector2 world)
		{
			Claim best = null; float bd = float.MaxValue;
			foreach (var c in ClaimSystem.All) { float d = Vector2.Distance(c.Center, world); if (d < bd) { bd = d; best = c; } }
			return best;
		}

		private static SoldierRecord LevyAt(Vector2 world)
		{
			var roster = RosterSystem.Instance; if (roster == null) return null;
			NPC best = null; float bd = 40f;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active || n.ModNPC is not SoldierNPC s || s.Record == null || s.Record.CommanderName != Main.LocalPlayer.name) continue;
				float d = Vector2.Distance(n.Center, world); if (d < bd) { bd = d; best = n; }
			}
			return best != null ? ((SoldierNPC)best.ModNPC).Record : null;
		}

		private static void LinkChest(Point t)
		{
			var c = ClaimSystem.Get(ActiveClaim); LinkingChest = false;
			if (c == null) return;
			int ci = Chest.FindChestByGuessing(t.X, t.Y);
			if (ci < 0) { Main.NewText(LevyUtil.T("Work.NoChest"), new Color(255, 200, 120)); return; }
			c.ChestX = Main.chest[ci].x; c.ChestY = Main.chest[ci].y; c.Haul = ClaimHaul.Chest;
			ClaimSystem.RequestRules(c);
			Main.NewText(LevyUtil.T("Work.ChestLinked", c.Name), new Color(160, 230, 160));
		}

		public void OpenPanel(Claim c)
		{
			if (_ui == null) return;
			ActiveClaim = c.Id; _showUntil = Main.GameUpdateCount + 60 * 10;
			_panel.Bind(c); _ui.SetState(_panel);
		}
		public void ClosePanel() { _ui?.SetState(null); LinkingChest = false; }

		public override void UpdateUI(GameTime gameTime)
		{
			if (_ui?.CurrentState == null) return;
			if (Main.gameMenu || Main.LocalPlayer.dead || ClaimSystem.Get(ActiveClaim) == null) { ClosePanel(); return; }
			_ui.Update(gameTime);
		}

		public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
		{
			if (_ui == null) return;
			int world = layers.FindIndex(l => l.Name.Equals("Vanilla: Interface Logic 1"));
			int inv = layers.FindIndex(l => l.Name.Equals("Vanilla: Inventory"));
			if (inv != -1)
				layers.Insert(inv + 1, new LegacyGameInterfaceLayer("Levy: Claim Panel", () =>
				{
					if (_ui.CurrentState != null) _ui.Draw(Main.spriteBatch, new GameTime());
					return true;
				}, InterfaceScaleType.UI));
			int mt = layers.FindIndex(l => l.Name.Equals("Vanilla: Mouse Text"));
			if (mt != -1)
				layers.Insert(mt, new LegacyGameInterfaceLayer("Levy: Claim Outlines", () => { DrawOutlines(Main.spriteBatch); return true; }, InterfaceScaleType.Game));
		}

		private static bool ShowOutlines => IsHolding || Main.GameUpdateCount < _showUntil;

		private static void DrawOutlines(SpriteBatch sb)
		{
			if (Main.gameMenu || !ShowOutlines) return;
			var px = TextureAssets.MagicPixel.Value;
			foreach (var c in ClaimSystem.All)
			{
				bool active = c.Id == ActiveClaim;
				Color col = (active ? new Color(255, 220, 120) : new Color(120, 220, 160)) * 0.9f;
				Rect(sb, px, c.X0, c.Y0, c.X1 + 1, c.Y1 + 1, col, active ? 3 : 2, c.Name + (WorkSystem.WorkersOn(c.Id) > 0 ? " (" + WorkSystem.WorkersOn(c.Id) + ")" : ""));
				if (c.Haul == ClaimHaul.Chest && c.ChestX >= 0)
				{
					Vector2 s = new Vector2(c.ChestX * 16, c.ChestY * 16) - Main.screenPosition;
					sb.Draw(px, new Rectangle((int)s.X - 2, (int)s.Y - 2, 36, 36), new Color(255, 220, 120) * 0.35f);
				}
			}
			if (_corner != null)
			{
				Point m = new Point((int)(Main.MouseWorld.X / 16f), (int)(Main.MouseWorld.Y / 16f));
				int x0 = Math.Min(_corner.Value.X, m.X), x1 = Math.Max(_corner.Value.X, m.X) + 1, y0 = Math.Min(_corner.Value.Y, m.Y), y1 = Math.Max(_corner.Value.Y, m.Y) + 1;
				Rect(sb, px, x0, y0, x1, y1, new Color(255, 255, 255) * 0.8f, 2, (x1 - x0) + " x " + (y1 - y0));
			}
		}

		private static void Rect(SpriteBatch sb, Texture2D px, int tx0, int ty0, int tx1, int ty1, Color col, int th, string label)
		{
			Vector2 o = -Main.screenPosition;
			int x0 = (int)(tx0 * 16 + o.X), y0 = (int)(ty0 * 16 + o.Y), x1 = (int)(tx1 * 16 + o.X), y1 = (int)(ty1 * 16 + o.Y);
			// dashed lines: 12 px on, 8 px off, so the blocks behind stay readable
			for (int x = x0; x < x1; x += 20) { int w = Math.Min(12, x1 - x); sb.Draw(px, new Rectangle(x, y0, w, th), col); sb.Draw(px, new Rectangle(x, y1 - th, w, th), col); }
			for (int y = y0; y < y1; y += 20) { int h = Math.Min(12, y1 - y); sb.Draw(px, new Rectangle(x0, y, th, h), col); sb.Draw(px, new Rectangle(x1 - th, y, th, h), col); }
			foreach (var (cx, cy) in new[] { (x0, y0), (x1, y0), (x0, y1), (x1, y1) }) sb.Draw(px, new Rectangle(cx - 4, cy - 4, 8, 8), col);
			if (!string.IsNullOrEmpty(label)) Utils.DrawBorderString(sb, label, new Vector2(x0 + 6, y0 + 6), col, 0.8f);
		}
	}

	/// <summary>The rules of one claim: what to take, whether workers may build, where the haul goes, how many workers, and the buttons to send them.</summary>
	internal sealed class ClaimPanel : UIState
	{
		private DraggablePanel _p;
		private Label _title, _info;
		private LevyButton _take, _build, _haul, _chest, _minus, _plus, _send, _squad, _del, _close;
		private Label _workers;
		private Claim _c;
		private const int W = 330, H = 262, M = 14;

		public override void OnInitialize()
		{
			_p = new DraggablePanel(); _p.SetPadding(0); _p.Width.Set(W, 0f); _p.Height.Set(H, 0f); _p.BackgroundColor = new Color(33, 43, 79) * 0.94f;
			_p.Left.Set(120, 0f); _p.Top.Set(180, 0f);
			_title = new Label("", 0.95f) { TextColor = new Color(255, 240, 140) }; _title.Left.Set(M, 0f); _title.Top.Set(10, 0f); _p.Append(_title);
			_close = new LevyButton("X", 0.8f, 26, 26, () => ClaimUI.Instance?.ClosePanel()); _close.Left.Set(W - 36, 0f); _close.Top.Set(6, 0f); _p.Append(_close);
			_info = new Label("", 0.75f) { TextColor = new Color(200, 215, 240) }; _info.Left.Set(M, 0f); _info.Top.Set(36, 0f); _p.Append(_info);
			_take = Btn(62, () => { _c.Take = (ClaimTake)(((int)_c.Take + 1) % 3); Push(); });
			_build = Btn(96, () => { _c.Building = !_c.Building; Push(); });
			_haul = Btn(130, () => { _c.Haul = (ClaimHaul)(((int)_c.Haul + 1) % 3); if (_c.Haul == ClaimHaul.Chest && !ClaimSystem.ValidChest(_c)) { ClaimUI.LinkingChest = true; Main.NewText(LevyUtil.T("Work.LinkHint"), new Color(230, 230, 190)); } Push(); });
			_chest = Btn(164, () => { ClaimUI.LinkingChest = true; Main.NewText(LevyUtil.T("Work.LinkHint"), new Color(230, 230, 190)); });
			_workers = new Label("", 0.85f) { TextColor = Color.White }; _workers.Left.Set(M, 0f); _workers.Top.Set(204, 0f); _p.Append(_workers);
			_minus = new LevyButton("-", 0.9f, 30, 28, () => { _c.Workers = Math.Max(1, _c.Workers - 1); Push(); }); _minus.Left.Set(W - M - 70, 0f); _minus.Top.Set(198, 0f); _p.Append(_minus);
			_plus = new LevyButton("+", 0.9f, 30, 28, () => { _c.Workers = Math.Min(Claim.MaxWorkers, _c.Workers + 1); Push(); }); _plus.Left.Set(W - M - 34, 0f); _plus.Top.Set(198, 0f); _p.Append(_plus);
			_send = new LevyButton(LevyUtil.T("Work.Send"), 0.8f, 98, 28, () => ClaimSystem.RequestSend(_c, false), LevyUtil.T("Work.SendHint")); _send.Left.Set(M, 0f); _send.Top.Set(H - 38, 0f); _p.Append(_send);
			_squad = new LevyButton(LevyUtil.T("Work.Squad"), 0.8f, 98, 28, () => ClaimSystem.RequestSend(_c, true), LevyUtil.T("Work.SquadHint")); _squad.Left.Set(M + 104, 0f); _squad.Top.Set(H - 38, 0f); _p.Append(_squad);
			_del = new LevyButton(LevyUtil.T("Work.Delete"), 0.8f, 98, 28, () => { var c = _c; ClaimUI.Instance?.ClosePanel(); ClaimSystem.RequestDelete(c); }, LevyUtil.T("Work.DeleteHint")); _del.Left.Set(M + 208, 0f); _del.Top.Set(H - 38, 0f); _p.Append(_del);
			Append(_p);
		}

		private LevyButton Btn(float top, Action click)
		{
			var b = new LevyButton("", 0.8f, W - M * 2, 28, click); b.Left.Set(M, 0f); b.Top.Set(top, 0f); _p.Append(b); return b;
		}

		private void Push() { ClaimSystem.RequestRules(_c); Refresh(); }

		public void Bind(Claim c) { _c = c; Refresh(); Recalculate(); }

		private void Refresh()
		{
			if (_c == null) return;
			_title.SetText(_c.Name);
			_info.SetText(LevyUtil.T("Work.Info", _c.W, _c.H, WorkSystem.WorkersOn(_c.Id)));
			_take.SetText(LevyUtil.T("Work.Take." + _c.Take)); _take.Hint = LevyUtil.T("Work.TakeHint");
			_build.SetText(LevyUtil.T(_c.Building ? "Work.BuildOn" : "Work.BuildOff")); _build.Hint = LevyUtil.T("Work.BuildHint");
			_haul.SetText(LevyUtil.T("Work.Haul." + _c.Haul)); _haul.Hint = LevyUtil.T("Work.HaulHint");
			_chest.SetText(LevyUtil.T(ClaimSystem.ValidChest(_c) ? "Work.ChestSet" : "Work.ChestPick")); _chest.Hint = LevyUtil.T("Work.ChestHint");
			_workers.SetText(LevyUtil.T("Work.Workers", _c.Workers));
		}

		private int _t;
		public override void Update(GameTime gameTime)
		{
			base.Update(gameTime);
			if (_p != null && _p.ContainsPoint(Main.MouseScreen)) Main.LocalPlayer.mouseInterface = true;
			if (_c != null && (++_t % 20) == 0) Refresh();
		}
	}
}
