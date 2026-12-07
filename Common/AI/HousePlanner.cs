using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terrarians.Helper;

namespace Terrarians.Common.AI
{
	public class HousePlan
	{
		public Queue<BlueprintTile> Queue;
		public int X, Y;           // origin tile (left edge, floor row)
		public HouseStyle Style;
		public Vector2 Home;       // world position to stand at when finished
		public bool NeedsWood;
	}

	/// <summary>Turns "I want to live here" into an ordered list of dig/place steps.</summary>
	public static class HousePlanner
	{
		/// <summary>Special BlueprintTile.TileID meaning "mine this tile out".</summary>
		public const ushort Dig = ushort.MaxValue;
		/// <summary>Special BlueprintTile.TileID meaning "fell the tree whose trunk base is here" (timed, one tree at a time).</summary>
		public const ushort ChopTree = ushort.MaxValue - 1;
		public static readonly HashSet<ushort> Furniture = new() { TileID.Tables, TileID.Beds, TileID.CookingPots, TileID.Toilets, TileID.Furnaces };

		public static bool IsSolid(Tile t) => t.HasTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType];

		public static HousePlan TryPlan(HouseStyle style, int cx, int cy) =>
			style == HouseStyle.Surface ? PlanSurface(cx, cy) : PlanBurrow(style, cx, cy);

		// ---------------------------------------------------------------- surface house (flat plot)
		/// <summary>
		/// Work order: 1) fell trees inside the footprint, 2) flatten: dig columns that stand above the floor, fill columns below it,
		/// 3) build the blueprint bottom-up. Nothing is cleared instantly and nothing is ever placed floating.
		/// </summary>
		static HousePlan PlanSurface(int cx, int cy)
		{
			BlueprintData data = HouseBlueprint.GetHouseBlueprint("forest", "wood");
			int width = data.totalWidth + 1;

			for (int offset = -10; offset <= 10; offset += 5)
			{
				int startX = cx + offset;
				if (!SurveyPlot(startX, width, cy, out int floorY, out int[] surfaces)) continue;

				var list = new List<BlueprintTile>();
				for (int x = startX - 2; x <= startX + width + 2; x++)
					for (int y = floorY - 14; y <= floorY + 1; y++)
						if (WorldGen.InWorld(x, y, 10) && TerrarianMind.IsTreeBase(x, y)) list.Add(new BlueprintTile(x - startX, y - floorY, ChopTree));

				for (int i = 0; i < width; i++)                              // too high: dig down to floor level (top first)
					for (int y = surfaces[i]; y <= floorY; y++) list.Add(new BlueprintTile(i, y - floorY, Dig));
				for (int i = 0; i < width; i++)                              // too low: fill up to just under the floor (bottom first)
					for (int y = surfaces[i] - 1; y > floorY; y--) list.Add(new BlueprintTile(i, y - floorY, TileID.Dirt));

				list.AddRange(data.tileGrid.OrderByDescending(t => t.RelativeY).ThenBy(t => t.RelativeX));

				return new HousePlan
				{
					Queue = new Queue<BlueprintTile>(list),
					X = startX, Y = floorY, Style = HouseStyle.Surface, NeedsWood = true,
					Home = new Vector2((startX + width / 2f) * 16f, (floorY - 2) * 16f),
				};
			}
			return null;
		}

		static bool SurveyPlot(int startX, int width, int aroundY, out int floorY, out int[] surfaces)
		{
			surfaces = new int[width];
			floorY = 0;
			int min = int.MaxValue, max = int.MinValue;
			for (int i = 0; i < width; i++)
			{
				int s = FindSurface(startX + i, aroundY);
				if (s < 0) return false;
				surfaces[i] = s;
				min = Math.Min(min, s);
				max = Math.Max(max, s);
				if (i > 0 && Math.Abs(s - surfaces[i - 1]) > 2) return false;
			}
			if (max - min > 4) return false;
			floorY = surfaces.OrderBy(v => v).ElementAt(width / 2) - 1; // median ground: least digging + filling overall
			return true;
		}

		public static int FindSurface(int x, int aroundY)
		{
			for (int y = aroundY - 12; y <= aroundY + 12; y++)
			{
				if (!WorldGen.InWorld(x, y, 10)) return -1;
				if (IsSolid(Main.tile[x, y]) && !IsSolid(Main.tile[x, y - 1]) && !IsSolid(Main.tile[x, y - 2]) && !IsSolid(Main.tile[x, y - 3]))
					return y;
			}
			return -1;
		}

		// ---------------------------------------------------------------- burrow (hillside / underground)
		/// <summary>
		/// Digs a room plus a 1:1 staircase tunnel up to open air. Hillside rooms sit just under the highest ground above them;
		/// underground rooms sit at a random depth between the dirt layer and the upper caverns. Needs no building materials.
		/// </summary>
		static HousePlan PlanBurrow(HouseStyle style, int cx, int cy)
		{
			const int H = 6;
			int W = Main.rand.Next(12, 19);

			for (int offset = -12; offset <= 12; offset += 6)
			{
				int startX = cx + offset;
				int maxSurface = int.MinValue;
				bool ok = true;
				for (int i = -1; i <= W; i++)
				{
					int s = FindSurface(startX + i, cy);
					if (s < 0) { ok = false; break; }
					maxSurface = Math.Max(maxSurface, s);
				}
				if (!ok) continue;

				int minFloor = maxSurface + 3 + H;
				int floorY = style == HouseStyle.Hillside
					? minFloor
					: Main.rand.Next(minFloor + 12, Math.Max(minFloor + 13, Math.Min(Main.maxTilesY - 260, (int)Main.rockLayer + 150)));
				if (floorY > Main.maxTilesY - 260) continue;
				if (!MostlySolid(startX - 1, floorY - H - 1, W + 2, H + 3)) continue;

				int dir = Main.rand.NextBool() ? 1 : -1;
				var tunnel = TunnelCells(startX, W, floorY, dir);
				if (tunnel == null) continue;

				var list = new List<BlueprintTile>();
				foreach (Point c in Enumerable.Reverse(tunnel)) // dig from the entrance inward so the Terrarian can follow
					list.Add(new BlueprintTile(c.X - startX, c.Y - floorY, Dig));

				for (int i = 0; i < W; i++) // room, starting at the tunnel side
				{
					int x = dir < 0 ? startX + i : startX + W - 1 - i;
					for (int y = floorY - 1; y >= floorY - H; y--)
						list.Add(new BlueprintTile(x - startX, y - floorY, Dig));
				}

				int bedRel = dir < 0 ? W - 5 : 2, potRel = dir < 0 ? 2 : W - 3, torchRel = dir < 0 ? W - 1 : 0;
				list.Add(new BlueprintTile(bedRel, -1, TileID.Beds));
				list.Add(new BlueprintTile(W / 2, -1, TileID.Tables));
				list.Add(new BlueprintTile(potRel, -1, TileID.CookingPots));
				list.Add(new BlueprintTile(torchRel, -3, TileID.Torches));

				return new HousePlan
				{
					Queue = new Queue<BlueprintTile>(list),
					X = startX, Y = floorY, Style = style, NeedsWood = false,
					Home = new Vector2((startX + W / 2f) * 16f, (floorY - 2) * 16f),
				};
			}
			return null;
		}

		static List<Point> TunnelCells(int startX, int W, int floorY, int dir)
		{
			int edgeX = dir < 0 ? startX : startX + W - 1;
			var cells = new List<Point>();
			for (int k = 1; k <= 220; k++)
			{
				int x = edgeX + dir * k, y = floorY - k; // y = the solid step we walk on
				if (!WorldGen.InWorld(x, y, 10)) return null;
				bool open = !IsSolid(Main.tile[x, y - 1]) && !IsSolid(Main.tile[x, y - 2]) && !IsSolid(Main.tile[x, y - 3]);
				if (open) return cells;
				cells.Add(new Point(x, y - 1));
				cells.Add(new Point(x, y - 2));
				cells.Add(new Point(x, y - 3));
			}
			return null; // too deep: pick another spot
		}

		static bool MostlySolid(int x, int y, int w, int h)
		{
			int solid = 0;
			for (int i = 0; i < w; i++)
				for (int j = 0; j < h; j++)
				{
					if (!WorldGen.InWorld(x + i, y + j, 5)) return false;
					Tile t = Main.tile[x + i, y + j];
					if (t.LiquidAmount > 0 || (t.HasTile && Main.tileDungeon[t.TileType])) return false;
					if (IsSolid(t)) solid++;
				}
			return solid >= w * h * 0.6f;
		}
	}
}
