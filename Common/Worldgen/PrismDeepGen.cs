using System;
using Terraria;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.WorldBuilding;
using Terrarians.Content.Tiles;
using static Terrarians.Common.Worldgen.WorldShapes;

namespace Terrarians.Common.Worldgen
{
	/// <summary>
	/// Kaleidoscope generation: each "cell" folds the plane into one wedge of an n-gon (D_n symmetry), then evaluates concentric polygonal
	/// rings (wall / corridor / glass / corridor) with radial spokes. Every cell therefore has perfect n-fold rotational + mirror symmetry.
	/// </summary>
	public class PrismDeepGen : GenPass
	{
		public PrismDeepGen() : base("Prism Deep", 1f) { }

		int stone, brick, glass, vein, hex, pillar;

		protected override void ApplyPass(GenerationProgress progress, GameConfiguration configuration)
		{
			progress.Message = "Folding space into polygons";
			Main.worldSurface = 120;
			Main.rockLayer = 200;

			stone = ModContent.TileType<PrismStone>(); brick = ModContent.TileType<PrismBrick>(); glass = ModContent.TileType<FacetGlass>();
			vein = ModContent.TileType<AuroraVein>(); hex = ModContent.TileType<HexPlating>(); pillar = ModContent.TileType<AxisPillar>();

			int W = Main.maxTilesX, H = Main.maxTilesY;
			for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) Set(x, y, stone);

			const int R = 115;
			int spacing = 2 * R + 30, cols = (W - 60) / spacing, x0 = (W - cols * spacing) / 2 + spacing / 2;
			int[] sides = { 6, 8, 5, 12, 7, 10, 9, 4 };
			int[] rowY = { H / 4, 3 * H / 4 };

			for (int r = 0; r < rowY.Length; r++)
			{
				for (int c = 0; c < cols; c++)
				{
					progress.Set((r * cols + c) / (float)(rowY.Length * cols));
					Cell(x0 + c * spacing, rowY[r], R, sides[(r * cols + c) % sides.Length]);
				}
				for (int c = 0; c < cols - 1; c++) Corridor(x0 + c * spacing + R - 4, x0 + (c + 1) * spacing - R + 4, rowY[r]);
			}
			Shaft(x0, rowY[0] + R - 6, rowY[1] - R + 6);

			Main.spawnTileX = x0;
			Main.spawnTileY = rowY[0];
		}

		void Cell(int cx, int cy, int R, int n)
		{
			double a = 2 * Math.PI / n;
			for (int dx = -R; dx <= R; dx++)
			{
				for (int dy = -R; dy <= R; dy++)
				{
					double r = Math.Sqrt(dx * dx + dy * dy);
					if (r > R) continue;

					double th = Math.Atan2(dy, dx);
					if (th < 0) th += 2 * Math.PI;
					double fold = Math.Abs(th % a - a / 2);       // mirror-fold into one wedge
					double d = r * Math.Cos(fold);                 // polygonal distance: constant d => straight n-gon edges
					double spokeDist = (a / 2 - fold) * r;         // arc distance to the nearest spoke, in tiles
					int ring = (int)(d / 6);

					int type = -1; // -1 = air
					if (r > R - 3) type = hex;
					else if (d < 3) type = -1;
					else if (d < 6) type = vein;
					else
					{
						bool spoke = spokeDist < 2.0;
						switch (ring % 4)
						{
							case 0: type = spoke ? -1 : (spokeDist < 4 && (ring / 4) % 2 == 0 ? vein : brick); break;   // wall, doorway on spokes
							case 2: type = spoke ? -1 : glass; break;
							default: type = spokeDist >= 2.0 && spokeDist < 3.0 ? pillar : -1; break;                  // corridor, pillars flank the doorway
						}
					}
					if (type < 0) Clear(cx + dx, cy + dy); else Set(cx + dx, cy + dy, type);
				}
			}
		}

		void Corridor(int xa, int xb, int cy)
		{
			for (int x = xa; x <= xb; x++)
			{
				for (int y = cy - 2; y <= cy + 2; y++) Clear(x, y);
				Set(x, cy + 3, brick);
				Set(x, cy - 3, (x - xa) % 12 == 0 ? vein : brick);
			}
		}

		void Shaft(int cx, int ya, int yb)
		{
			for (int y = ya; y <= yb; y++)
			{
				for (int x = cx - 2; x <= cx + 2; x++) Clear(x, y);
				Set(cx - 3, y, (y - ya) % 12 == 0 ? vein : brick);
				Set(cx + 3, y, brick);
			}
		}
	}
}
