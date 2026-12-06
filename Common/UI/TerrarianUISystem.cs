using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;
using Terrarians.Content.NPCs;

namespace Terrarians.Common.UI
{
	public class TerrarianUISystem : ModSystem
	{
		UserInterface ui;
		TerrarianPanelState state;
		GameTime lastUpdate;

		public override void Load()
		{
			if (Main.dedServ) return;
			ui = new UserInterface();
			state = new TerrarianPanelState();
			state.Activate();
		}

		public override void Unload() { ui = null; state = null; }

		public void Open(Terrarian t) { state.Open(t); ui.SetState(state); }
		public void Close() => ui?.SetState(null);

		public override void UpdateUI(GameTime gameTime)
		{
			lastUpdate = gameTime;
			if (ui?.CurrentState != null) ui.Update(gameTime);
		}

		public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
		{
			int i = layers.FindIndex(l => l.Name.Equals("Vanilla: Mouse Text"));
			if (i == -1) return;
			layers.Insert(i, new LegacyGameInterfaceLayer("Terrarians: Interaction Panel", () =>
			{
				if (ui?.CurrentState != null && lastUpdate != null) ui.Draw(Main.spriteBatch, lastUpdate);
				return true;
			}, InterfaceScaleType.UI));
		}
	}
}
