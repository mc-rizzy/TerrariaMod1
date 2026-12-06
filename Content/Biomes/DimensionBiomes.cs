using System;
using Terraria;
using Terraria.ModLoader;
using Terrarians.Content.Tiles;

namespace Terrarians.Content.Biomes
{
	public class DimensionTileCounts : ModSystem
	{
		public int Prism, Neon, Ruin, Maya;

		public override void TileCountsAvailable(ReadOnlySpan<int> c)
		{
			Prism = c[ModContent.TileType<PrismStone>()] + c[ModContent.TileType<PrismBrick>()];
			Neon = c[ModContent.TileType<SkylineConcrete>()] + c[ModContent.TileType<CarbonSteel>()];
			Ruin = c[ModContent.TileType<CrackedConcrete>()] + c[ModContent.TileType<MossyRubble>()];
			Maya = c[ModContent.TileType<CarvedLimestone>()] + c[ModContent.TileType<MossedLimestone>()];
		}
	}

	// Display names: Mods.Terrarians.Biomes.<ClassName>.DisplayName in the .hjson. Music/backgrounds can be added later.
	public class PrismDeepBiome : ModBiome
	{
		public override SceneEffectPriority Priority => SceneEffectPriority.BiomeHigh;
		public override bool IsBiomeActive(Player p) => ModContent.GetInstance<DimensionTileCounts>().Prism >= 50;
	}
	public class NeonMeridianBiome : ModBiome
	{
		public override SceneEffectPriority Priority => SceneEffectPriority.BiomeHigh;
		public override bool IsBiomeActive(Player p) => ModContent.GetInstance<DimensionTileCounts>().Neon >= 50;
	}
	public class HollowMetropolisBiome : ModBiome
	{
		public override SceneEffectPriority Priority => SceneEffectPriority.BiomeHigh;
		public override bool IsBiomeActive(Player p) => ModContent.GetInstance<DimensionTileCounts>().Ruin >= 50;
	}
	public class AhauTerracesBiome : ModBiome
	{
		public override SceneEffectPriority Priority => SceneEffectPriority.BiomeHigh;
		public override bool IsBiomeActive(Player p) => ModContent.GetInstance<DimensionTileCounts>().Maya >= 50;
	}
}
