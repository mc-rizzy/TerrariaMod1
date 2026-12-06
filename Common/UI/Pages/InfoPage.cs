using Terraria;
using Terraria.UI;
using Terrarians.Common.AI;
using Terrarians.Content.NPCs;

namespace Terrarians.Common.UI.Pages
{
	public class InfoPage : ITerrarianInteraction
	{
		public string Title => "Overview";
		public bool IsAvailable(Terrarian npc, Player player) => true;

		public void Build(UIElement container, Terrarian npc, Player player)
		{
			string nature = npc.Stewardship < 0.3f ? "Doesn't bother replanting"
				: npc.Stewardship < 0.7f ? "Replants now and then" : "Devoted to the forest";
			string home = npc.HasHome ? $"{npc.HouseStyle} home" : $"Homeless (prefers a {npc.HouseStyle.ToString().ToLower()} home)";

			string[] lines =
			{
				$"Lifestyle: {npc.Lifestyle}",
				$"Profession: {(npc.Profession == Profession.None ? "None" : "Wood farmer")}",
				$"Attitude to nature: {nature}",
				$"Physical {npc.Physical}   Intelligence {npc.Intelligence}   Wealth {npc.Wealth}   Social {npc.Social:0.#}",
				$"Housing: {home}",
				$"Purse: {TerrarianEconomy.Format(npc.Money)}",
				$"Currently: {npc.Mind.Goal}",
				$"Remembers {npc.Mind.Memory.Regions.Count} general area(s) of the world",
				$"Opinion of you: {(npc.PlayerAffinity < 0.2f ? "Stranger" : npc.PlayerAffinity < 0.6f ? "Friendly" : "Close friend")}",
			};
			for (int i = 0; i < lines.Length; i++) UIHelpers.Text(container, lines[i], 4f, 4f + i * 28f);
		}
	}
}
