using Microsoft.Xna.Framework;
using Terraria.ID;
using Terrarians.Content.Items;

// THE HOLLOW METROPOLIS: the same kind of city, long after. Overgrown and rusting.
namespace Terrarians.Content.Tiles
{
	public class CrackedConcrete : BiomeBlock<CrackedConcreteItem> { protected override Color MapColor => new(115, 115, 110); }
	public class RustedGirder : BiomeBlock<RustedGirderItem> { protected override Color MapColor => new(140, 80, 50); protected override int DustKind => DustID.Iron; }
	public class MossyRubble : BiomeBlock<MossyRubbleItem> { protected override Color MapColor => new(80, 110, 60); protected override int DustKind => DustID.Grass; }
	public class OvergrownAsphalt : BiomeBlock<OvergrownAsphaltItem> { protected override Color MapColor => new(55, 80, 50); protected override int DustKind => DustID.Grass; }
	public class ShatteredGlass : BiomeBlock<ShatteredGlassItem> { protected override Color MapColor => new(140, 170, 170); protected override bool SeeThrough => true; protected override int DustKind => DustID.Glass; }
}
namespace Terrarians.Content.Items
{
	using Terrarians.Content.Tiles;
	public class CrackedConcreteItem : BlockItem<CrackedConcrete> { }
	public class RustedGirderItem : BlockItem<RustedGirder> { }
	public class MossyRubbleItem : BlockItem<MossyRubble> { }
	public class OvergrownAsphaltItem : BlockItem<OvergrownAsphalt> { }
	public class ShatteredGlassItem : BlockItem<ShatteredGlass> { }
}
