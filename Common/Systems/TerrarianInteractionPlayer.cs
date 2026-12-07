using Terraria;
using Terraria.ModLoader;
using Terrarians.Common.UI;
using Terrarians.Content.NPCs;

namespace Terrarians.Common.Systems
{
	/// <summary>
	/// Right-clicking a Terrarian opens the panel. This no longer goes through the vanilla town-NPC chat window, which needs a
	/// "chat button" and other town-NPC plumbing and was the reason the interact option disappeared.
	/// </summary>
	public class TerrarianInteractionPlayer : ModPlayer
	{
		public override void PostUpdate()
		{
			if (Player.whoAmI != Main.myPlayer || Main.dedServ || Main.gamePaused || Player.dead || Main.playerInventory) return;
			if (!(Main.mouseRight && Main.mouseRightRelease)) return;
			if (ModContent.GetInstance<TerrarianUISystem>().IsOpen) return;

			Terrarian t = TerrarianUISystem.Hovered(Player);
			if (t == null) return;
			Main.mouseRightRelease = false;
			t.TryOpenInteraction(Player);
		}
	}
}
