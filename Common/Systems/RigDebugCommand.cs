using Terraria;
using Terraria.ModLoader;
using Terrarians.Common.UI;
using Terrarians.Helper;

namespace Terrarians.Common.Systems
{
	/// <summary>/rig toggles the limb-origin dots + hitbox outline. /rigedit opens the live rig editor.</summary>
	public class RigDebugCommand : ModCommand
	{
		public override CommandType Type => CommandType.Chat;
		public override string Command => "rig";
		public override string Description => "Toggle Terrarian rig debug overlay";

		public override void Action(CommandCaller caller, string input, string[] args)
		{
			RigTuning.ShowDebug = !RigTuning.ShowDebug;
			Main.NewText("Rig debug: " + (RigTuning.ShowDebug ? "on" : "off"));
		}
	}

	public class RigEditCommand : ModCommand
	{
		public override CommandType Type => CommandType.Chat;
		public override string Command => "rigedit";
		public override string Description => "Open the live Terrarian rig editor";

		public override void Action(CommandCaller caller, string input, string[] args) =>
			ModContent.GetInstance<RigEditorSystem>().Toggle();
	}
}
