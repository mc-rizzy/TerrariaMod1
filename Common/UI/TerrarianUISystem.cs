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
		public Terrarian Current { get; private set; }

		public bool IsOpen => ui?.CurrentState != null;

		public override void Load()
		{
			if (Main.dedServ) return;
			ui = new UserInterface();
			state = new TerrarianPanelState();
			state.Activate();
		}

		public override void Unload() { ui = null; state = null; Current = null; }

		public void Open(Terrarian t)
		{
			if (Current != null) Current.IsTalking = false;
			Current = t;
			t.IsTalking = true;
			state.Open(t);
			ui.SetState(state);
		}

		public void Close()
		{
			if (Current != null) Current.IsTalking = false;
			Current = null;
			ui?.SetState(null);
		}

		/// <summary>The Terrarian under the mouse cursor and within ~10 tiles of the player, if any.</summary>
		public static Terrarian Hovered(Player p)
		{
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active || n.ModNPC is not Terrarian t) continue;
				Rectangle r = n.getRect();
				r.Inflate(10, 12);
				if (r.Contains(Main.MouseWorld.ToPoint()) && p.Distance(n.Center) < 160f) return t;
			}
			return null;
		}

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
				else if (!Main.playerInventory && !Main.LocalPlayer.dead && Hovered(Main.LocalPlayer) is Terrarian h)
					Utils.DrawBorderString(Main.spriteBatch, $"{h.NPC.GivenName}  (right-click)", Main.MouseScreen + new Vector2(18f, 18f), Color.White);
				return true;
			}, InterfaceScaleType.UI));
		}
	}
}
