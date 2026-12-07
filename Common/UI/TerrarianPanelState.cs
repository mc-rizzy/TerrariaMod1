using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.ModLoader;
using Terraria.UI;
using Terrarians.Content.NPCs;

namespace Terrarians.Common.UI
{
	public class TerrarianPanelState : UIState
	{
		UIPanel root, content;
		UIText header;
		UIElement tabBar;
		Terrarian target;

		public override void OnInitialize()
		{
			root = new UIPanel();
			root.Width.Set(580f, 0f);
			root.Height.Set(430f, 0f);
			root.HAlign = 0.5f;
			root.VAlign = 0.5f;
			root.SetPadding(12f);
			Append(root);

			header = new UIText("", 1f);
			header.Top.Set(2f, 0f);
			root.Append(header);

			var close = new UITextPanel<string>("X", 0.8f);
			close.Left.Set(-40f, 1f);
			close.Width.Set(40f, 0f);
			close.Height.Set(30f, 0f);
			close.OnLeftClick += (_, _) => ModContent.GetInstance<TerrarianUISystem>().Close();
			root.Append(close);

			tabBar = new UIElement();
			tabBar.Width.Set(0f, 1f);
			tabBar.Height.Set(34f, 0f);
			tabBar.Top.Set(36f, 0f);
			root.Append(tabBar);

			content = new UIPanel();
			content.Width.Set(0f, 1f);
			content.Height.Set(-84f, 1f);
			content.Top.Set(80f, 0f);
			content.SetPadding(8f);
			root.Append(content);
		}

		public void Open(Terrarian t)
		{
			target = t;
			header.SetText($"{t.NPC.GivenName}  -  {t.Lifestyle}");
			tabBar.RemoveAllChildren();

			var pages = TerrarianInteractions.All.Where(p => p.IsAvailable(t, Main.LocalPlayer)).ToList();
			for (int i = 0; i < pages.Count; i++)
			{
				var page = pages[i];
				UIHelpers.Button(tabBar, page.Title, i * 118f, 0f, 110f, () => Select(page));
			}
			if (pages.Count > 0) Select(pages[0]);
		}

		void Select(ITerrarianInteraction page)
		{
			content.RemoveAllChildren();
			page.Build(content, target, Main.LocalPlayer);
		}

		public override void Update(GameTime gameTime)
		{
			base.Update(gameTime);
			Player p = Main.LocalPlayer;
			if (target == null || !target.IsTalking || !target.NPC.active || p.dead || p.Distance(target.NPC.Center) > 16 * 14)
			{
				ModContent.GetInstance<TerrarianUISystem>().Close();
				return;
			}
			if (root.ContainsPoint(Main.MouseScreen)) p.mouseInterface = true;
		}
	}
}
