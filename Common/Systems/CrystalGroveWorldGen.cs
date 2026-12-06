using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Generation;
using Terraria.IO;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;
using Terrarians.Content.NPCs;
using Terrarians.Content.Tiles;

namespace Terrarians.Common.Systems
{
	public class CrystalGroveWorldGen : ModSystem
	{
		public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
		{
			// Pass names: https://github.com/tModLoader/tModLoader/wiki/Vanilla-World-Generation-Steps
			int shinies = tasks.FindIndex(g => g.Name.Equals("Shinies"));
			if (shinies != -1)
				tasks.Insert(shinies + 1, new PassLegacy("Terrarians Crystal Groves", GenerateGroves));

			int guide = tasks.FindIndex(g => g.Name.Equals("Guide"));
			if (guide != -1)
				tasks.Insert(guide + 1, new PassLegacy("Terrarians Settlers", SpawnSettlers));
		}

		static void GenerateGroves(GenerationProgress progress, GameConfiguration configuration)
		{
			progress.Message = "Growing crystal groves";
			int count = Math.Max(2, Main.maxTilesX / 1000); // small=4, medium=6, large=8
			int type = ModContent.TileType<CrystalStone>();

			for (int n = 0; n < count; n++)
			{
				progress.Set(n / (float)count);
				for (int attempt = 0; attempt < 300; attempt++)
				{
					int rx = WorldGen.genRand.Next(30, 56), ry = WorldGen.genRand.Next(14, 26);
					int x = WorldGen.genRand.Next(rx + 150, Main.maxTilesX - rx - 150);
					int y = WorldGen.genRand.Next((int)Main.rockLayer + ry + 40, Main.maxTilesY - 250 - ry);
					var area = new Rectangle(x - rx - 5, y - ry - 5, rx * 2 + 10, ry * 2 + 10);

					if (!CanPlace(x, y, rx, ry, area)) continue;
					Carve(x, y, rx, ry, type);
					GenVars.structures.AddProtectedStructure(area, 10);
					break;
				}
			}
		}

		static bool CanPlace(int x, int y, int rx, int ry, Rectangle area)
		{
			if (!GenVars.structures.CanPlace(area, 10)) return false;
			for (int s = 0; s < 40; s++)
			{
				int sx = x + WorldGen.genRand.Next(-rx, rx), sy = y + WorldGen.genRand.Next(-ry, ry);
				Tile t = Main.tile[sx, sy];
				if (t.HasTile && (Main.tileDungeon[t.TileType] || t.TileType == TileID.LihzahrdBrick)) return false;
			}
			return true;
		}

		static void Carve(int cx, int cy, int rx, int ry, int crystalType)
		{
			for (int i = cx - rx - 2; i <= cx + rx + 2; i++)
			{
				for (int j = cy - ry - 2; j <= cy + ry + 2; j++)
				{
					float dx = (i - cx) / (float)rx, dy = (j - cy) / (float)ry;
					float d = dx * dx + dy * dy + WorldGen.genRand.NextFloat(-0.06f, 0.06f); // ragged edge
					Tile t = Main.tile[i, j];

					if (d < 0.7f)
					{
						t.HasTile = false;
						t.LiquidAmount = 0;
					}
					else if (d < 1f)
					{
						t.HasTile = true;
						t.TileType = (ushort)crystalType;
						WorldGen.SquareTileFrame(i, j, true);
					}
				}
			}

			// Veins of crystal growing out into the surrounding rock.
			for (int k = 0; k < 14; k++)
			{
				double angle = WorldGen.genRand.NextDouble() * MathHelper.TwoPi;
				int px = cx + (int)(Math.Cos(angle) * rx), py = cy + (int)(Math.Sin(angle) * ry);
				WorldGen.TileRunner(px, py, WorldGen.genRand.Next(4, 9), WorldGen.genRand.Next(4, 9), crystalType);
			}
		}

		static void SpawnSettlers(GenerationProgress progress, GameConfiguration configuration)
		{
			progress.Message = "Settling Terrarians";
			for (int i = 0; i < 3; i++)
			{
				int x = (Main.spawnTileX + (i - 1) * 6) * 16;
				int y = (Main.spawnTileY - 3) * 16;
				NPC.NewNPC(new EntitySource_WorldGen(), x, y, ModContent.NPCType<Terrarian>());
			}
		}
	}
}
