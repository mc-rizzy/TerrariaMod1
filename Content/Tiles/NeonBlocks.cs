using Microsoft.Xna.Framework;
using Terraria.ID;
using Terrarians.Content.Items;

// NEON MERIDIAN: the intact futuristic skyline.
namespace Terrarians.Content.Tiles
{
	public class SkylineConcrete : BiomeBlock<SkylineConcreteItem> { protected override Color MapColor => new(150, 155, 160); }
	public class CarbonSteel : BiomeBlock<CarbonSteelItem> { protected override Color MapColor => new(50, 55, 65); protected override int DustKind => DustID.Iron; }
	public class SmartGlass : BiomeBlock<SmartGlassItem> { protected override Color MapColor => new(120, 200, 230); protected override bool SeeThrough => true; protected override int DustKind => DustID.Glass; }
	public class NeonStrip : BiomeBlock<NeonStripItem> { protected override Color MapColor => new(255, 60, 200); protected override Color Glow => new(255, 60, 200); }
	public class Asphalt : BiomeBlock<AsphaltItem> { protected override Color MapColor => new(40, 40, 45); }
	public class PlasmaPanel : BiomeBlock<PlasmaPanelItem> { protected override Color MapColor => new(60, 230, 255); protected override Color Glow => new(60, 230, 255); }
}
namespace Terrarians.Content.Items
{
	using Terrarians.Content.Tiles;
	public class SkylineConcreteItem : BlockItem<SkylineConcrete> { }
	public class CarbonSteelItem : BlockItem<CarbonSteel> { }
	public class SmartGlassItem : BlockItem<SmartGlass> { }
	public class NeonStripItem : BlockItem<NeonStrip> { }
	public class AsphaltItem : BlockItem<Asphalt> { }
	public class PlasmaPanelItem : BlockItem<PlasmaPanel> { }
}
