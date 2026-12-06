using Microsoft.Xna.Framework;
using Terraria.ID;
using Terrarians.Content.Items;

// AHAU TERRACES: primitive stepped-pyramid civilisation, far older than anything else out there. Or is it?
namespace Terrarians.Content.Tiles
{
	public class CarvedLimestone : BiomeBlock<CarvedLimestoneItem> { protected override Color MapColor => new(200, 185, 150); }
	public class MossedLimestone : BiomeBlock<MossedLimestoneItem> { protected override Color MapColor => new(130, 150, 90); protected override int DustKind => DustID.Grass; }
	public class JadeBlock : BiomeBlock<JadeBlockItem> { protected override Color MapColor => new(40, 170, 120); protected override Color Glow => new(10, 70, 50); }
	public class SunGold : BiomeBlock<SunGoldItem> { protected override Color MapColor => new(240, 190, 40); protected override Color Glow => new(200, 150, 30); protected override int DustKind => DustID.GoldCoin; }
	public class ObsidianMirror : BiomeBlock<ObsidianMirrorItem> { protected override Color MapColor => new(25, 20, 35); protected override Color Glow => new(30, 20, 60); }
	public class GlyphStone : BiomeBlock<GlyphStoneItem> { protected override Color MapColor => new(170, 140, 100); }
}
namespace Terrarians.Content.Items
{
	using Terrarians.Content.Tiles;
	public class CarvedLimestoneItem : BlockItem<CarvedLimestone> { }
	public class MossedLimestoneItem : BlockItem<MossedLimestone> { }
	public class JadeBlockItem : BlockItem<JadeBlock> { }
	public class SunGoldItem : BlockItem<SunGold> { }
	public class ObsidianMirrorItem : BlockItem<ObsidianMirror> { }
	public class GlyphStoneItem : BlockItem<GlyphStone> { }
}
