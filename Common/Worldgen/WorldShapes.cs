using Terraria;
using Terraria.ID;

namespace Terrarians.Common.Worldgen
{
	public static class WorldShapes
	{
		public static bool In(int x, int y) => WorldGen.InWorld(x, y, 2);

		public static void Set(int x, int y, int type)
		{
			if (!In(x, y)) return;
			Tile t = Main.tile[x, y];
			t.HasTile = true;
			t.TileType = (ushort)type;
			t.Slope = SlopeType.Solid;
			t.IsHalfBlock = false;
			t.LiquidAmount = 0;
		}

		public static void Clear(int x, int y)
		{
			if (!In(x, y)) return;
			Tile t = Main.tile[x, y];
			t.HasTile = false;
			t.LiquidAmount = 0;
		}

		public static void Water(int x, int y)
		{
			if (!In(x, y)) return;
			Tile t = Main.tile[x, y];
			t.HasTile = false;
			t.LiquidType = LiquidID.Water;
			t.LiquidAmount = 255;
		}

		public static void Rect(int x, int y, int w, int h, int type)
		{
			for (int i = 0; i < w; i++) for (int j = 0; j < h; j++) Set(x + i, y + j, type);
		}

		public static void ClearRect(int x, int y, int w, int h)
		{
			for (int i = 0; i < w; i++) for (int j = 0; j < h; j++) Clear(x + i, y + j);
		}
	}
}
