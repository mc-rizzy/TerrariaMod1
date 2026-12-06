using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terrarians.Content.Items;

namespace Terrarians.Content.Tiles
{
	// Needs art: Content/Tiles/CrystalStone.png (16x16 tiles in the standard 18x18-cell tile sheet layout).
	public class CrystalStone : ModTile
	{
		public override void SetStaticDefaults()
		{
			Main.tileSolid[Type] = true;
			Main.tileMergeDirt[Type] = true;
			Main.tileBlockLight[Type] = true;
			Main.tileLighted[Type] = true;

			AddMapEntry(new Color(110, 190, 255));
			DustType = DustID.Ice;
			HitSound = SoundID.Tink;
			MinPick = 0;
			RegisterItemDrop(ModContent.ItemType<CrystalStoneItem>());
		}

		public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
		{
			r = 0.15f; g = 0.35f; b = 0.55f;
		}
	}
}
