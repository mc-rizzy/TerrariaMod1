using System;
using Terraria;
using Terraria.ModLoader;
using Terrarians.Content.Tiles;

namespace Terrarians.Content.Biomes
{
	/// <summary>Counts crystal tiles near the player (the game calls this once per biome scan).</summary>
	public class CrystalGroveTileCount : ModSystem
	{
		public int Count;
		public override void TileCountsAvailable(ReadOnlySpan<int> tileCounts) => Count = tileCounts[ModContent.TileType<CrystalStone>()];
	}

	// Add later: Music, BackgroundPath/UndergroundBackgroundStyle (needs background art), MapBackground.
	// Display name goes in the .hjson: Mods.Terrarians.Biomes.CrystalGroveBiome.DisplayName
	public class CrystalGroveBiome : ModBiome
	{
		public override SceneEffectPriority Priority => SceneEffectPriority.BiomeLow;

		public override bool IsBiomeActive(Player player) =>
			ModContent.GetInstance<CrystalGroveTileCount>().Count >= 100;
	}
}
