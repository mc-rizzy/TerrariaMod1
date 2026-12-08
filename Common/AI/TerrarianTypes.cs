namespace Terrarians.Common.AI
{
	public enum Lifestyle { Melee, Magic, Ranger, Summoner, Builder, Miner, Angler, Herbalist, Explorer, Gardener, Merchant }
	public enum Profession { None, WoodFarmer }
	public enum HouseStyle { Surface, Hillside, Underground }
	public enum TerrarianGoal { Idle, Explore, GatherWood, GatherStone, BuildHouse, Socialize, Hobby, Farm, Defend, Craft, Flee }

	public static class LifestyleInfo
	{
		public static bool IsCombat(Lifestyle l) => l <= Lifestyle.Summoner; // first four enum values
	}
}
