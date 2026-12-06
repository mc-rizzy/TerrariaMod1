using System;
using Terraria;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.WorldBuilding;
using Terrarians.Content.Tiles;
using static Terrarians.Common.Worldgen.WorldShapes;

namespace Terrarians.Common.Worldgen
{
	/// <summary>
	/// West -> east: Ahau Terraces (Maya) | Hollow Metropolis (ruins) | open sea with a small arrival island | Neon Meridian (intact city).
	/// The same skyline appears twice, ruined and intact, a very old civilisation sits beyond the ruins, and nothing explains any of it.
	/// </summary>
	public class FarShoresGen : GenPass
	{
		public FarShoresGen() : base("Far Shores", 1f) { }

		sealed class Palette { public int Wall, Glass, Floor, Trim; }
		Palette city, ruin;
		int limestone, mossed, jade, gold, obsidian, glyph, moss, oasphalt, asphalt;

		protected override void ApplyPass(GenerationProgress progress, GameConfiguration configuration)
		{
			int W = Main.maxTilesX, H = Main.maxTilesY, ground = H / 2;
			Main.worldSurface = ground + 60;
			Main.rockLayer = ground + 260;

			limestone = ModContent.TileType<CarvedLimestone>(); mossed = ModContent.TileType<MossedLimestone>(); jade = ModContent.TileType<JadeBlock>();
			gold = ModContent.TileType<SunGold>(); obsidian = ModContent.TileType<ObsidianMirror>(); glyph = ModContent.TileType<GlyphStone>();
			moss = ModContent.TileType<MossyRubble>(); oasphalt = ModContent.TileType<OvergrownAsphalt>(); asphalt = ModContent.TileType<Asphalt>();
			city = new Palette { Wall = ModContent.TileType<CarbonSteel>(), Glass = ModContent.TileType<SmartGlass>(), Floor = ModContent.TileType<SkylineConcrete>(), Trim = ModContent.TileType<NeonStrip>() };
			ruin = new Palette { Wall = ModContent.TileType<RustedGirder>(), Glass = ModContent.TileType<ShatteredGlass>(), Floor = ModContent.TileType<CrackedConcrete>(), Trim = 0 };

			int mayaEnd = (int)(W * 0.14), ruinEnd = (int)(W * 0.38), seaEnd = (int)(W * 0.62);

			// ---- 1. terrain profile ----
			progress.Message = "Raising the far shores";
			int[] top = new int[W];
			bool[] island = new bool[W];
			for (int x = 0; x < W; x++)
			{
				double n = Math.Sin(x * 0.013) * 5 + Math.Sin(x * 0.041 + 1) * 2;
				if (x < mayaEnd) top[x] = ground + (int)(n * 1.5);
				else if (x < ruinEnd || x >= seaEnd) top[x] = ground + (int)(n * 0.4);
				else
				{
					double t = (x - ruinEnd) / (double)(seaEnd - ruinEnd);
					island[x] = Math.Abs(t - 0.5) < 0.07;
					top[x] = island[x] ? ground - 3 : ground + (int)(Math.Min(1.0, Math.Sin(Math.PI * t) * 1.6) * 110);
				}
			}

			// ---- 2. fill ground + sea ----
			for (int x = 0; x < W; x++)
			{
				bool sea = x >= ruinEnd && x < seaEnd;
				int surface = x < mayaEnd ? mossed : x < ruinEnd ? oasphalt : sea ? (island[x] ? TileID.Grass : TileID.Sand) : asphalt;
				for (int y = top[x]; y < H; y++)
				{
					int d = y - top[x];
					Set(x, y, d < 4 ? surface : d < 40 ? (sea && !island[x] ? TileID.Sand : TileID.Dirt) : TileID.Stone);
				}
				if (sea) for (int y = ground; y < top[x]; y++) Water(x, y);
			}
			progress.Set(0.3f);

			// ---- 3. east: the intact skyline ----
			progress.Message = "Raising the Neon Meridian";
			int spireX = (seaEnd + W) / 2;
			Tower(spireX - 15, 30, 440, top[spireX], city, false);
			for (int x = seaEnd + 30; x < W - 60;)
			{
				int w = WorldGen.genRand.Next(18, 37);
				if (Math.Abs(x + w / 2 - spireX) > 40) Tower(x, w, WorldGen.genRand.Next(60, 300), top[x + w / 2], city, false);
				x += w + WorldGen.genRand.Next(8, 17);
			}
			progress.Set(0.6f);

			// ---- 4. west-centre: the same city, long dead ----
			progress.Message = "Letting the Hollow Metropolis rot";
			for (int x = mayaEnd + 30; x < ruinEnd - 30;)
			{
				int w = WorldGen.genRand.Next(18, 37);
				Tower(x, w, WorldGen.genRand.Next(50, 260), top[x + w / 2], ruin, true);
				Mound(x + w / 2, top[x + w / 2]);
				x += w + WorldGen.genRand.Next(8, 17);
			}
			Overgrow(mayaEnd, ruinEnd, ground);

			// ---- 5. far west: pyramids ----
			progress.Message = "Carving the Ahau Terraces";
			for (int cx = 170; cx < mayaEnd - 90; cx += 260) Pyramid(cx, top[cx], 96);

			Main.spawnTileX = (ruinEnd + seaEnd) / 2;
			Main.spawnTileY = ground - 14;
		}

		void Tower(int x0, int w, int h, int gy, Palette p, bool ruined)
		{
			var cut = new int[w];
			for (int i = 0; i < w; i += 4)
			{
				int c = ruined ? (int)(h * (0.35 + 0.65 * WorldGen.genRand.NextDouble())) : h;
				for (int j = i; j < Math.Min(w, i + 4); j++) cut[j] = c;
			}

			for (int dx = 0; dx < w; dx++)
			{
				bool edge = dx < 2 || dx >= w - 2;
				for (int dy = 0; dy < cut[dx]; dy++)
				{
					int x = x0 + dx, y = gy - 1 - dy, band = dy % 7;
					if (edge && dx < 2 && dy >= 1 && dy <= 3) { Clear(x, y); continue; } // street-level door

					if (edge)
					{
						bool win = band >= 2 && band <= 4;
						if (p.Trim != 0 && dy % 21 == 20) Set(x, y, p.Trim);
						else if (win) { if (ruined && WorldGen.genRand.NextDouble() < 0.25) Clear(x, y); else Set(x, y, p.Glass); }
						else Set(x, y, p.Wall);
					}
					else if (band == 0 && !(dx >= w / 2 - 1 && dx <= w / 2 + 1)) Set(x, y, p.Floor); // floors, with a stairwell gap
					else Clear(x, y);
				}
			}

			if (!ruined)
			{
				for (int dx = 0; dx < w; dx++) Set(x0 + dx, gy - 1 - h, p.Floor);
				if (p.Trim != 0) for (int k = 0; k < 14; k++) Set(x0 + w / 2, gy - 2 - h - k, p.Trim); // antenna
			}
		}

		void Mound(int cx, int gy)
		{
			for (int dx = -6; dx <= 6; dx++)
				for (int dy = 0; dy < 6 - Math.Abs(dx); dy++)
					if (!Main.tile[cx + dx, gy - 1 - dy].HasTile) Set(cx + dx, gy - 1 - dy, moss);
		}

		void Overgrow(int x0, int x1, int ground)
		{
			int cracked = ModContent.TileType<CrackedConcrete>(), rust = ModContent.TileType<RustedGirder>();
			for (int x = x0; x < x1; x++)
				for (int y = ground - 320; y < ground + 2; y++)
				{
					Tile t = Main.tile[x, y];
					if (t.HasTile && (t.TileType == cracked || t.TileType == rust) && !Main.tile[x, y - 1].HasTile && WorldGen.genRand.NextDouble() < 0.35)
						Set(x, y, moss);
				}
		}

		void Pyramid(int cx, int gy, int w0)
		{
			// foundation so uneven ground never leaves gaps under the base tier
			for (int dx = -w0 / 2; dx <= w0 / 2; dx++)
				for (int dy = 0; dy < 16; dy++)
					if (In(cx + dx, gy + dy) && !Main.tile[cx + dx, gy + dy].HasTile) Set(cx + dx, gy + dy, mossed);

			int tiers = (w0 - 8) / 8 + 1;
			for (int k = 0; k < tiers; k++)
			{
				int w = w0 - 8 * k, y0 = gy - 3 * (k + 1); // each tier is 3 tall: a jumpable step
				for (int dx = -w / 2; dx <= w / 2; dx++)
					for (int dy = 0; dy < 3; dy++)
					{
						bool edge = dx == -w / 2 || dx == w / 2;
						int type = edge && dy == 0 ? jade : (dy == 1 && dx % 4 == 0 ? glyph : (WorldGen.genRand.NextDouble() < 0.15 ? mossed : limestone));
						Set(cx + dx, y0 + dy, type);
					}
			}

			// sun chamber inside tier kc+1, entered from the west across the top of tier kc
			int kc = (w0 - 24) / 8, ty = gy - 3 * (kc + 1);
			ClearRect(cx - 8, ty - 3, 5, 3);                            // doorway through the west face of the tier
			ClearRect(cx - 3, ty - 3, 7, 3);                            // chamber interior
			for (int dx = -3; dx <= 3; dx++) Set(cx + dx, ty, gold);    // gilded floor
			Set(cx, ty - 1, gold);                                       // altar
			Set(cx + 3, ty - 2, obsidian);                               // the mirror on the back wall
		}
	}
}
