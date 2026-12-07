using System.Linq;
using Terraria;
using Terraria.ID;
using Terrarians.Content.NPCs;

namespace Terrarians.Common.AI
{
	/// <summary>Uses the game's real recipe list. Only simple recipes (plain ingredients, at most a Work Bench) are allowed.</summary>
	public static class TerrarianCrafting
	{
		public static Recipe Find(int resultType)
		{
			for (int i = 0; i < Recipe.numRecipes; i++)
			{
				Recipe r = Main.recipe[i];
				if (r.createItem.type != resultType || r.Disabled) continue;
				if (r.acceptedGroups.Count > 0 || r.Conditions.Count > 0) continue;       // recipe groups / special conditions: not supported yet
				if (r.requiredTile.Any(t => t != TileID.WorkBenches)) continue;
				return r;
			}
			return null;
		}

		public static bool NeedsBench(Recipe r) => r.requiredTile.Count > 0;
		public static bool HasIngredients(Terrarian t, Recipe r) => r.requiredItem.All(n => t.CountItem(n.type) >= n.stack);

		public static void Craft(Terrarian t, Recipe r)
		{
			foreach (Item n in r.requiredItem) t.TryConsume(n.type, n.stack);
			t.AddItem(Terrarian.MakeItem(r.createItem.type, r.createItem.stack));
		}
	}
}
