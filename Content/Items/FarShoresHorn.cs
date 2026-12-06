using SubworldLibrary;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terrarians.Common.Subworlds;

namespace Terrarians.Content.Items
{
	public class FarShoresHorn : ModItem
	{
		public override void SetDefaults()
		{
			Item.width = 24; Item.height = 24; Item.maxStack = 1;
			Item.useStyle = ItemUseStyleID.HoldUp;
			Item.useTime = Item.useAnimation = 45;
			Item.rare = ItemRarityID.Green;
			Item.UseSound = SoundID.Item28;
		}

		public override bool? UseItem(Player player)
		{
			if (SubworldSystem.Current != null) SubworldSystem.Exit();
			else SubworldSystem.Enter<FarShores>();
			return true;
		}

		public override void AddRecipes() =>
			CreateRecipe().AddIngredient(ItemID.Wood, 100).AddIngredient(ItemID.Rope, 20).AddTile(TileID.WorkBenches).Register();
	}
}
