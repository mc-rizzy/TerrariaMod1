using Terraria;
using Terraria.ModLoader;
using Terrarians.Content.Tiles;

namespace Terrarians.Content.Items
{
	// Needs art: Content/Items/CrystalStoneItem.png (the placeable block's inventory icon).
	public class CrystalStoneItem : ModItem
	{
		public override void SetStaticDefaults() => Item.ResearchUnlockCount = 100;

		public override void SetDefaults()
		{
			Item.DefaultToPlaceableTile(ModContent.TileType<CrystalStone>());
			Item.width = 12;
			Item.height = 12;
			Item.maxStack = Item.CommonMaxStack;
		}
	}
}
