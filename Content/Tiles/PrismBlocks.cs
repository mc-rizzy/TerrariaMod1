using Microsoft.Xna.Framework;
using Terraria.ID;
using Terrarians.Content.Items;

// THE PRISM DEEP: symmetrical, crystalline, mathematical.
namespace Terrarians.Content.Tiles
{
	public class PrismStone : BiomeBlock<PrismStoneItem> { protected override Color MapColor => new(70, 50, 120); }
	public class PrismBrick : BiomeBlock<PrismBrickItem> { protected override Color MapColor => new(110, 80, 170); }
	public class FacetGlass : BiomeBlock<FacetGlassItem> { protected override Color MapColor => new(160, 220, 255); protected override bool SeeThrough => true; protected override int DustKind => DustID.Glass; }
	public class AuroraVein : BiomeBlock<AuroraVeinItem> { protected override Color MapColor => new(90, 255, 200); protected override Color Glow => new(90, 255, 200); }
	public class HexPlating : BiomeBlock<HexPlatingItem> { protected override Color MapColor => new(60, 60, 90); }
	public class AxisPillar : BiomeBlock<AxisPillarItem> { protected override Color MapColor => new(200, 170, 255); protected override Color Glow => new(110, 90, 150); }
}
namespace Terrarians.Content.Items
{
	using Terrarians.Content.Tiles;
	public class PrismStoneItem : BlockItem<PrismStone> { }
	public class PrismBrickItem : BlockItem<PrismBrick> { }
	public class FacetGlassItem : BlockItem<FacetGlass> { }
	public class AuroraVeinItem : BlockItem<AuroraVein> { }
	public class HexPlatingItem : BlockItem<HexPlating> { }
	public class AxisPillarItem : BlockItem<AxisPillar> { }
}
