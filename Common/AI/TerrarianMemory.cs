using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Terrarians.Common.AI
{
	public enum ResourceKind { Forest, Ore, Water }

	/// <summary>Roughly 3 bytes of "I think there's X around here" per 40x40-tile region. No tile-level detail.</summary>
	public struct RegionInfo
	{
		public byte Forest, Ore, Water;
		public byte Get(ResourceKind k) => k switch { ResourceKind.Forest => Forest, ResourceKind.Ore => Ore, _ => Water };
	}

	/// <summary>Coarse long-term memory. Capped, blurry, and it fades over time unless re-confirmed by sight.</summary>
	public class RegionMemory
	{
		public const int RegionTiles = 40;
		public const int MaxRegions = 24;
		readonly Dictionary<Point, RegionInfo> regions = new();

		public int Count => regions.Count;
		public static Point RegionOf(int tx, int ty) => new(tx / RegionTiles, ty / RegionTiles);
		public static Vector2 CenterOf(Point r) => new((r.X + 0.5f) * RegionTiles * 16f, (r.Y + 0.5f) * RegionTiles * 16f);

		public void Observe(Point r, int forest, int ore, int water)
		{
			bool isNew = !regions.TryGetValue(r, out RegionInfo old);
			byte Blend(byte o, int seen) => (byte)Math.Clamp(isNew ? seen : (o + seen * 3) / 4, 0, 255);
			regions[r] = new RegionInfo { Forest = Blend(old.Forest, forest), Ore = Blend(old.Ore, ore), Water = Blend(old.Water, water) };

			if (regions.Count > MaxRegions)
			{
				Point worst = regions.Where(kv => kv.Key != r).OrderBy(kv => kv.Value.Forest + kv.Value.Ore + kv.Value.Water).First().Key;
				regions.Remove(worst);
			}
		}

		public bool TryBest(ResourceKind kind, Vector2 from, out Point best)
		{
			best = default;
			float bestScore = 0f;
			foreach (var kv in regions)
			{
				int level = kv.Value.Get(kind);
				if (level <= 0) continue;
				float score = level - Vector2.Distance(from, CenterOf(kv.Key)) / 16f * 0.15f; // nearer is better
				if (score > bestScore) { bestScore = score; best = kv.Key; }
			}
			return bestScore > 0f;
		}

		/// <summary>"I went there and it wasn't what I remembered."</summary>
		public void Weaken(Point r, ResourceKind kind)
		{
			if (!regions.TryGetValue(r, out RegionInfo i)) return;
			if (kind == ResourceKind.Forest) i.Forest /= 2;
			else if (kind == ResourceKind.Ore) i.Ore /= 2;
			else i.Water /= 2;
			regions[r] = i;
		}

		public void Fade()
		{
			foreach (Point k in regions.Keys.ToList())
			{
				RegionInfo i = regions[k];
				if (i.Forest > 0) i.Forest--;
				if (i.Ore > 0) i.Ore--;
				if (i.Water > 0) i.Water--;
				if (i.Forest + i.Ore + i.Water == 0) regions.Remove(k); else regions[k] = i;
			}
		}

		public int[] Save() => regions.SelectMany(kv => new int[] { kv.Key.X, kv.Key.Y, kv.Value.Forest, kv.Value.Ore, kv.Value.Water }).ToArray();

		public void Load(int[] a)
		{
			regions.Clear();
			for (int i = 0; i + 4 < a.Length; i += 5)
				regions[new Point(a[i], a[i + 1])] = new RegionInfo { Forest = (byte)a[i + 2], Ore = (byte)a[i + 3], Water = (byte)a[i + 4] };
		}
	}

	/// <summary>Short-term tile memory: small, FIFO, forgets the oldest entries.</summary>
	public class CappedPointList
	{
		readonly List<Point> items = new();
		readonly int cap;
		public CappedPointList(int cap) { this.cap = cap; }
		public int Count => items.Count;
		public IReadOnlyList<Point> Items => items;
		public void Add(Point p) { if (items.Contains(p)) return; if (items.Count >= cap) items.RemoveAt(0); items.Add(p); }
		public void Remove(Point p) => items.Remove(p);
		public void RemoveAll(Predicate<Point> match) => items.RemoveAll(match);
	}

	public class TerrarianMemory
	{
		public readonly CappedPointList Trees = new(20), Ores = new(20), Water = new(10), Herbs = new(12), Stones = new(20), FarmSaplings = new(12);
		public readonly RegionMemory Regions = new();
		public readonly Dictionary<Guid, float> Affinity = new(); // relationships with other Terrarians, -1..1
		public HousePlan Plan;
	}
}
