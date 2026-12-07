using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terrarians.Content.Projectiles;

namespace Terrarians.Content.Items
{
	// Needs art: Content/Items/ApprenticeWand.png (placeholder included). The projectile lives in Projectiles/TerrarianBolt.cs.
	public class ApprenticeWand : ModItem
	{
		public override void SetDefaults()
		{
			Item.damage = 12;
			Item.DamageType = DamageClass.Magic;
			Item.mana = 3;
			Item.width = 32;
			Item.height = 32;
			Item.useTime = 28;
			Item.useAnimation = 28;
			Item.useStyle = ItemUseStyleID.Shoot;
			Item.noMelee = true;
			Item.knockBack = 2f;
			Item.value = Item.buyPrice(silver: 5);
			Item.rare = ItemRarityID.Green;
			Item.UseSound = SoundID.Item8;
			Item.autoReuse = true;
			Item.shoot = ModContent.ProjectileType<TerrarianBolt>();
			Item.shootSpeed = 9f;
		}

		public override void AddRecipes() =>
			CreateRecipe().AddIngredient(ItemID.Wood, 8).AddIngredient(ItemID.FallenStar, 1).AddTile(TileID.WorkBenches).Register();
	}
}
