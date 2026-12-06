using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.UI;
using Terrarians.Common.AI;
using Terrarians.Content.NPCs;

namespace Terrarians.Common.UI.Pages
{
	public class TradePage : ITerrarianInteraction
	{
		public string Title => "Trade";
		public bool IsAvailable(Terrarian npc, Player player) => true;

		bool selling;
		string status = "";

		public void Build(UIElement container, Terrarian npc, Player player)
		{
			container.RemoveAllChildren();
			UIHelpers.Button(container, "Buy", 0f, 0f, 90f, () => { selling = false; status = ""; Build(container, npc, player); });
			UIHelpers.Button(container, "Sell", 98f, 0f, 90f, () => { selling = true; status = ""; Build(container, npc, player); });

			long yours = Utils.CoinsCount(out _, player.inventory);
			UIHelpers.Text(container, $"You: {TerrarianEconomy.Format(yours)}   {npc.NPC.GivenName}: {TerrarianEconomy.Format(npc.Money)}", 200f, 6f, 0.75f);
			UIHelpers.Text(container, status, 4f, 40f, 0.75f);

			var list = new UIList();
			list.Top.Set(66f, 0f);
			list.Width.Set(-26f, 1f);
			list.Height.Set(-66f, 1f);
			list.ListPadding = 4f;
			var bar = new UIScrollbar();
			bar.Top.Set(70f, 0f);
			bar.HAlign = 1f;
			bar.Height.Set(-76f, 1f);
			list.SetScrollbar(bar);
			container.Append(list);
			container.Append(bar);

			void Refresh() => Build(container, npc, player);

			if (!selling)
			{
				foreach (var g in npc.Inventory.Where(i => !i.IsAir).GroupBy(i => i.type))
				{
					int type = g.Key, count = g.Sum(i => i.stack);
					long price = TerrarianEconomy.BuyPrice(npc, type);
					list.Add(Row($"{Name(type)} x{count}", TerrarianEconomy.Format(price) + " ea", qty =>
					{
						qty = Math.Min(qty, count);
						if (!player.BuyItem(price * qty)) { status = "You can't afford that."; Refresh(); return; }
						npc.TryConsume(type, qty);
						npc.Money += price * qty;
						player.QuickSpawnItem(npc.NPC.GetSource_GiftOrReward(), type, qty);
						status = $"Bought {qty} {Name(type)}.";
						Refresh();
					}));
				}
				if (list.Count == 0) status = "Nothing for sale.";
			}
			else
			{
				var groups = new Dictionary<int, int>();
				for (int i = 0; i < 50; i++)
				{
					Item it = player.inventory[i];
					if (it.IsAir || it.favorited || TerrarianEconomy.IsCoin(it.type) || TerrarianEconomy.SellPrice(npc, it.type) <= 0) continue;
					groups[it.type] = groups.GetValueOrDefault(it.type) + it.stack;
				}
				foreach (var kv in groups)
				{
					int type = kv.Key, count = kv.Value;
					long price = TerrarianEconomy.SellPrice(npc, type);
					list.Add(Row($"{Name(type)} x{count}", TerrarianEconomy.Format(price) + " ea", qty =>
					{
						qty = Math.Min(qty, count);
						if (npc.Money < price * qty) { status = $"{npc.NPC.GivenName} can't afford that."; Refresh(); return; }
						for (int n = 0; n < qty; n++) player.ConsumeItem(type);
						npc.AddItem(Terrarian.MakeItem(type, qty));
						TerrarianEconomy.PayPlayer(player, npc, price * qty);
						status = $"Sold {qty} {Name(type)}.";
						Refresh();
					}));
				}
				if (list.Count == 0) status = "Nothing they want.";
			}
		}

		static string Name(int type) => ContentSamples.ItemsByType[type].Name;

		static UIElement Row(string label, string price, Action<int> act)
		{
			var row = new UIPanel();
			row.Width.Set(0f, 1f);
			row.Height.Set(40f, 0f);
			row.SetPadding(4f);
			UIHelpers.Text(row, label, 4f, 6f, 0.8f);
			UIHelpers.Text(row, price, 230f, 6f, 0.8f);
			UIHelpers.Button(row, "x1", 360f, 0f, 50f, () => act(1), 28f);
			UIHelpers.Button(row, "x10", 416f, 0f, 60f, () => act(10), 28f);
			return row;
		}
	}
}
