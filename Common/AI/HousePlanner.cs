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
		public bool NeedsWood;     // needs building material (wood, or stone for the brick tier)
		public Rectangle Bounds;   // tiles this plan touches (used to stop Terrarians overlapping)
	}

	/// <summary>Turns "I want to live here" into an ordered list of dig/place steps.</summary>
	public static class HousePlanner
	{
		/// <summary>Special BlueprintTile.TileID meaning "mine this tile out".</summary>
		public const ushort Dig = ushort.MaxValue;
		/// <summary>Special BlueprintTile.TileID meaning "fell the tree whose trunk base is here" (timed, one tree at a time).</summary>
		public const ushort ChopTree = ushort.MaxValue - 1;
		/// <summary>TileID >= WallBase and < ChopTree means "place background wall (TileID - WallBase)".</summary>
		public const ushort WallBase = 40000;
		public static readonly HashSet<ushort> Furniture = new() { TileID.Tables, TileID.Beds, TileID.CookingPots, TileID.Toilets, TileID.Furnaces };

		public static bool IsSolid(Tile t) => t.HasTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType];

		/// <summary>True if any tile within r of (x,y) holds liquid. Breaking a block next to water floods the room, so we never do.</summary>
		public static bool NearLiquid(int x, int y, int r = 1)
		{
			for (int i = x - r; i <= x + r; i++)
				for (int j = y - r; j <= y + r; j++)
					if (WorldGen.InWorld(i, j, 5) && Main.tile[i, j].LiquidAmount > 0) return true;
			return false;
		}

		/// <summary>Quality tier: 0 = wood, 1 = stone brick.</summary>
		static (ushort block, ushort wall) Palette(int tier) => tier == 1 ? (TileID.GrayBrick, WallID.GrayBrick) : (TileID.WoodBlock, WallID.Wood);

		public static HousePlan TryPlan(HouseStyle style, int cx, int cy, int tier, Func<Rectangle, bool> isFree) =>
			style == HouseStyle.Surface ? PlanSurface(cx, cy, tier, isFree) : PlanBurrow(style, cx, cy, tier, isFree);

		/// <summary>Cheap "is there a flat, dry plot of this width close by?" check (used to prefer a normal house).</summary>
		public static bool HasFlatPlot(int cx, int cy, int width)
		{
			for (int offset = -15; offset <= 15; offset += 5)
				if (SurveyPlot(cx + offset, width, cy, out _, out _)) return true;
			return false;
		}

		static Rectangle BoundsOf(List<BlueprintTile> list, int ox, int oy)
		{
			int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
			foreach (BlueprintTile t in list)
			{
				int x = ox + t.RelativeX, y = oy + t.RelativeY;
				minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
			}
			return new Rectangle(minX - 1, minY - 1, maxX - minX + 3, maxY - minY + 3);
		}

		// ---------------------------------------------------------------- surface house (flat plot)
		/// <summary>
		/// Work order: 1) fell trees inside the footprint, 2) flatten: dig columns that stand above the floor, fill columns below it,
		/// 3) build the structure bottom-up, 4) hang background walls. Nothing is cleared instantly and nothing is placed floating.
		/// </summary>
		static HousePlan PlanSurface(int cx, int cy, int tier, Func<Rectangle, bool> isFree)
		{
			BlueprintData data = HouseBlueprint.GetHouseBlueprint("forest", "wood");
			int width = data.totalWidth + 1, roomH = Math.Max(5, data.totalHeight);
			(ushort block, ushort wall) = Palette(tier);

			foreach (int offset in new[] { 0, 5, -5, 10, -10, 15, -15, 20, -20, 30, -30, 40, -40 })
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

				// the structure itself, in the chosen material
				list.AddRange(data.tileGrid
					.Select(t => new BlueprintTile(t.RelativeX, t.RelativeY, t.TileID == TileID.WoodBlock || t.TileID == TileID.Stone ? block : t.TileID, t.Style))
					.OrderByDescending(t => t.RelativeY).ThenBy(t => t.RelativeX));

				// background walls over the whole interior so it reads as a proper room
				for (int y = -(roomH - 1); y <= -1; y++)
					for (int i = 1; i < width - 1; i++) list.Add(new BlueprintTile(i, y, (ushort)(WallBase + wall)));

				Rectangle bounds = BoundsOf(list, startX, floorY);
				if (!isFree(bounds)) continue;

				return new HousePlan
				{
					Queue = new Queue<BlueprintTile>(list),
					X = startX, Y = floorY, Style = HouseStyle.Surface, NeedsWood = true, Bounds = bounds,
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
				if (Main.tile[startX + i, s - 1].LiquidAmount > 0 || Main.tile[startX + i, s].LiquidAmount > 0) return false; // no ponds
				surfaces[i] = s;
				min = Math.Min(min, s);
				max = Math.Max(max, s);
				if (i > 0 && Math.Abs(s - surfaces[i - 1]) > 2) return false;
			}
			if (max - min > 4) return false;
			floorY = surfaces.OrderBy(v => v).ElementAt(width / 2) - 1; // median ground: least digging + filling overall
			for (int i = 0; i < width; i += 3)                           // nothing wet in the airspace the house will occupy
				for (int y = floorY - 9; y <= floorY; y += 3)
					if (Main.tile[startX + i, y].LiquidAmount > 0) return false;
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
		/// Digs a room plus a 1:1 staircase tunnel up to open air, then lines the room with a built frame (roof, side walls),
		/// hangs background walls and furnishes it. Hillside rooms sit just under the highest ground above them; underground rooms
		/// sit at a random depth. Refuses any spot where a dug block would touch water.
		/// </summary>
		static HousePlan PlanBurrow(HouseStyle style, int cx, int cy, int tier, Func<Rectangle, bool> isFree)
		{
			const int H = 6;
			int W = Main.rand.Next(12, 19);
			(ushort block, ushort wall) = Palette(tier);

			foreach (int offset in new[] { 0, -8, 8, -16, 16, -24, 24, -32, 32 })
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
				if (!MostlySolid(startX - 1, floorY - H - 2, W + 2, H + 5)) continue;

				int dir = Main.rand.NextBool() ? 1 : -1;
				var tunnel = TunnelCells(startX, W, floorY, dir);
				if (tunnel == null) continue;
				var tunnelSet = new HashSet<Point>(tunnel);

				// every cell we will dig: tunnel, interior and the one-block shell around the room
				var digs = new List<Point>(Enumerable.Reverse(tunnel)); // entrance first so the Terrarian can follow
				for (int i = 0; i < W; i++)
				{
					int x = dir < 0 ? startX + i : startX + W - 1 - i;
					for (int y = floorY - 1; y >= floorY - H; y--) digs.Add(new Point(x, y));
				}
				var frame = new List<Point>();
				for (int x = startX - 1; x <= startX + W; x++) frame.Add(new Point(x, floorY - H - 1));              // roof
				for (int y = floorY - H; y <= floorY - 1; y++) { frame.Add(new Point(startX - 1, y)); frame.Add(new Point(startX + W, y)); } // side walls
				frame.RemoveAll(p => tunnelSet.Contains(p));                                                           // keep the doorway open
				digs.AddRange(frame);

				if (digs.Any(p => NearLiquid(p.X, p.Y, 2))) continue; // never risk flooding the home

				var list = new List<BlueprintTile>();
				foreach (Point p in digs) list.Add(new BlueprintTile(p.X - startX, p.Y - floorY, Dig));
				foreach (Point p in frame) list.Add(new BlueprintTile(p.X - startX, p.Y - floorY, block));
				for (int y = floorY - H; y <= floorY - 1; y++)
					for (int x = startX; x < startX + W; x++) list.Add(new BlueprintTile(x - startX, y - floorY, (ushort)(WallBase + wall)));

				int bedRel = dir < 0 ? W - 5 : 2, potRel = dir < 0 ? 2 : W - 3, torchRel = dir < 0 ? W - 1 : 0;
				list.Add(new BlueprintTile(bedRel, -1, TileID.Beds));
				list.Add(new BlueprintTile(W / 2, -1, TileID.Tables));
				list.Add(new BlueprintTile(potRel, -1, TileID.CookingPots));
				list.Add(new BlueprintTile(torchRel, -3, TileID.Torches));

				Rectangle bounds = BoundsOf(list, startX, floorY);
				if (!isFree(bounds)) continue;

				return new HousePlan
				{
					Queue = new Queue<BlueprintTile>(list),
					X = startX, Y = floorY, Style = style, NeedsWood = true, Bounds = bounds,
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
