using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terrarians.Content.NPCs;

namespace Terrarians.Common.AI
{
	/// <summary>
	/// Everything is stored as COPPER (long). Copper/silver/gold/platinum are interchangeable: 100 cu = 1 ag, 100 ag = 1 au, 100 au = 1 pt.
	/// Terrarians absorb any coin they pick up into their purse and pay out in whatever coins make exact change.
	/// </summary>
	public static class TerrarianEconomy
	{
		public static long CoinValue(int type) => type switch
		{
			ItemID.CopperCoin => 1L,
			ItemID.SilverCoin => 100L,
			ItemID.GoldCoin => 10_000L,
			ItemID.PlatinumCoin => 1_000_000L,
			_ => 0L,
		};

		public static bool IsCoin(int type) => CoinValue(type) > 0;

		public static string Format(long copper)
		{
			// Coin names instead of c/s/g/p: the game font draws "11c" as "llc", which read like a bug.
			if (copper <= 0) return "0 Cu";
			long p = copper / 1_000_000, g = copper / 10_000 % 100, s = copper / 100 % 100, c = copper % 100;
			string r = "";
			if (p > 0) r += p + " Pt ";
			if (g > 0) r += g + " Au ";
			if (s > 0) r += s + " Ag ";
			if (c > 0) r += c + " Cu";
			return r.Trim();
		}

		static bool IsStaple(int type) => type == ItemID.Wood || type == ItemID.Acorn || type == ItemID.DirtBlock || type == ItemID.StoneBlock;

		/// <summary>Vanilla value, with a small floor for staples whose vanilla value is 0.</summary>
		public static int BaseValue(int type)
		{
			int v = ContentSamples.ItemsByType[type].value;
			return v > 0 ? v : (IsStaple(type) ? 10 : 0);
		}

		/// <summary>What the player pays this Terrarian per unit.</summary>
		public static long BuyPrice(Terrarian npc, int type)
		{
			float m = 1.1f + (npc.Social - 5f) * 0.02f;
			if (npc.Profession == Profession.WoodFarmer && type == ItemID.Wood) m *= 0.8f; // farmers undercut
			return Math.Max(1L, (long)(BaseValue(type) * MathHelper.Clamp(m, 0.7f, 1.4f)));
		}

		/// <summary>What this Terrarian pays the player per unit (0 = not interested).</summary>
		public static long SellPrice(Terrarian npc, int type)
		{
			int b = BaseValue(type);
			if (b <= 0) return 0;
			return Math.Max(1L, (long)(b * 0.4f * MathHelper.Clamp(1f - (npc.Social - 5f) * 0.01f, 0.8f, 1.2f)));
		}

		public static void PayPlayer(Player player, Terrarian npc, long copper)
		{
			npc.Money -= copper;
			int[] coins = Utils.CoinsSplit(copper); // copper, silver, gold, platinum
			int[] ids = { ItemID.CopperCoin, ItemID.SilverCoin, ItemID.GoldCoin, ItemID.PlatinumCoin };
			for (int i = 0; i < 4; i++)
				if (coins[i] > 0) player.QuickSpawnItem(npc.NPC.GetSource_GiftOrReward(), ids[i], coins[i]);
		}

		/// <summary>Terrarian-to-Terrarian: buyer purchases spare wood. Both purses use the same copper units.</summary>
		public static bool TryTrade(Terrarian buyer, Terrarian seller)
		{
			const int want = ItemID.Wood;
			int spare = seller.CountItem(want) - 30;
			if (spare <= 0) return false;
			long unit = BuyPrice(seller, want);
			int qty = (int)Math.Min(Math.Min(spare, 20), buyer.Money / unit);
			if (qty <= 0) return false;

			seller.TryConsume(want, qty);
			buyer.AddItem(Terrarian.MakeItem(want, qty));
			buyer.Money -= unit * qty;
			seller.Money += unit * qty;
			return true;
		}
	}
}
