using System.Collections.Generic;
using SubworldLibrary;
using Terraria;
using Terraria.WorldBuilding;
using Terrarians.Common.Worldgen;

namespace Terrarians.Common.Subworlds
{
	/// <summary>"Below the bottom of the world". Requires the SubworldLibrary mod (build.txt: modReferences = SubworldLibrary).</summary>
	public class PrismDeep : Subworld
	{
		public override int Width => 1400;
		public override int Height => 900;
		public override bool ShouldSave => true;
		public override bool NormalUpdates => false;
		public override List<GenPass> Tasks => new() { new PrismDeepGen() };
		public override void OnLoad() { Main.dayTime = false; Main.time = 0; }
	}
}
