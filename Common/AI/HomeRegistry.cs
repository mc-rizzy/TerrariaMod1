using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Terrarians.Common.AI
{
	/// <summary>World-wide list of claimed building plots (planned or finished homes), so two Terrarians never build on top of each other.</summary>
	public static class HomeRegistry
	{
		static readonly Dictionary<Guid, Rectangle> claims = new();

		public static bool IsFree(Guid owner, Rectangle area)
		{
			area.Inflate(4, 3); // keep a little gap between neighbours
			foreach (var kv in claims)
				if (kv.Key != owner && kv.Value.Intersects(area)) return false;
			return true;
		}

		public static void Claim(Guid owner, Rectangle area) => claims[owner] = area;
		public static void Release(Guid owner) => claims.Remove(owner);
		public static void Clear() => claims.Clear();
	}
}
