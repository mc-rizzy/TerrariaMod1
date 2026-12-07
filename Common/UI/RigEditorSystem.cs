using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;

namespace Terrarians.Common.UI
{
	public class RigEditorSystem : ModSystem
	{
		UserInterface ui;
		RigEditorState state;
		GameTime last;

		public override void Load()
		{
			if (Main.dedServ) return;
			ui = new UserInterface();
			state = new RigEditorState();
			state.Activate();
		}

		public override void Unload() { ui = null; state = null; }
		public void Toggle() { if (ui?.CurrentState != null) Close(); else ui?.SetState(state); }
		public void Close() => ui?.SetState(null);

		public override void UpdateUI(GameTime gameTime) { last = gameTime; if (ui?.CurrentState != null) ui.Update(gameTime); }

		public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
		{
			int i = layers.FindIndex(l => l.Name.Equals("Vanilla: Mouse Text"));
			if (i == -1) return;
			layers.Insert(i, new LegacyGameInterfaceLayer("Terrarians: Rig Editor", () =>
			{
				if (ui?.CurrentState != null && last != null) ui.Draw(Main.spriteBatch, last);
				return true;
			}, InterfaceScaleType.UI));
		}
	}
}
