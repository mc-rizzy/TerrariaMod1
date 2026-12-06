using SubworldLibrary;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terrarians.Common.Subworlds;

namespace Terrarians.Content.Items
{
	public class DeepGateKey : ModItem
	{
		public override void SetDefaults()
		{
			Item.width = 24; Item.height = 24; Item.maxStack = 1;
			Item.useStyle = ItemUseStyleID.HoldUp;
			Item.useTime = Item.useAnimation = 45;
			Item.rare = ItemRarityID.Cyan;
			Item.UseSound = SoundID.Item29;
		}

		public override bool? UseItem(Player player)
		{
			if (SubworldSystem.Current != null) SubworldSystem.Exit();
			else SubworldSystem.Enter<PrismDeep>();
			return true;
		}

		public override void AddRecipes() =>
			CreateRecipe().AddIngredient<CrystalStoneItem>(30).AddIngredient(ItemID.FallenStar, 5).AddTile(TileID.Anvils).Register();
	}
}
