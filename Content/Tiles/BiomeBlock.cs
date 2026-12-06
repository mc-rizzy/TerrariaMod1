using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terrarians.Content.Tiles
{
	/// <summary>Base for decorative biome blocks. A block = one 3-line class + one empty item class (see *Blocks.cs files).</summary>
	public abstract class BiomeBlock<TItem> : ModTile where TItem : ModItem
	{
		protected abstract Color MapColor { get; }
		protected virtual Color Glow => Color.Black;     // anything other than black emits light of this colour
		protected virtual bool SeeThrough => false;      // glass: light passes through
		protected virtual int DustKind => DustID.Stone;

		public override void SetStaticDefaults()
		{
			Main.tileSolid[Type] = true;
			Main.tileMergeDirt[Type] = true;
			Main.tileBlockLight[Type] = !SeeThrough;
			Main.tileLighted[Type] = Glow != Color.Black;
			AddMapEntry(MapColor);
			DustType = DustKind;
			HitSound = SeeThrough ? SoundID.Shatter : SoundID.Tink;
			RegisterItemDrop(ModContent.ItemType<TItem>());
		}

		public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
		{
			if (Glow == Color.Black) return;
			r = Glow.R / 255f; g = Glow.G / 255f; b = Glow.B / 255f;
		}
	}
}

namespace Terrarians.Content.Items
{
	public abstract class BlockItem<TTile> : ModItem where TTile : ModTile
	{
		public override void SetStaticDefaults() => Item.ResearchUnlockCount = 100;

		public override void SetDefaults()
		{
			Item.DefaultToPlaceableTile(ModContent.TileType<TTile>());
			Item.width = 12;
			Item.height = 12;
			Item.maxStack = Item.CommonMaxStack;
		}
	}
}
