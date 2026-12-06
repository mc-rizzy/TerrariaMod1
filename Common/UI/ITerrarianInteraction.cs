using System.Collections.Generic;
using Terraria;
using Terraria.UI;
using Terrarians.Common.UI.Pages;
using Terrarians.Content.NPCs;

namespace Terrarians.Common.UI
{
	/// <summary>One tab in the Terrarian panel. Add a class + register it below to add a new interaction (hire, gift, quests, ...).</summary>
	public interface ITerrarianInteraction
	{
		string Title { get; }
		bool IsAvailable(Terrarian npc, Player player);
		void Build(UIElement container, Terrarian npc, Player player);
	}

	public static class TerrarianInteractions
	{
		public static readonly List<ITerrarianInteraction> All = new()
		{
			new InfoPage(),
			new TradePage(),
			new TalkPage(),
			// new HirePage(), new GiftPage(), new QuestPage() ...
		};
	}
}
