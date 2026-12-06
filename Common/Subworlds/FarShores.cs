using System.Collections.Generic;
using SubworldLibrary;
using Terraria;
using Terraria.WorldBuilding;
using Terrarians.Common.Worldgen;

namespace Terrarians.Common.Subworlds
{
	/// <summary>"Past the edges of the ocean": a wide world of three landmasses around a central sea.</summary>
	public class FarShores : Subworld
	{
		public override int Width => 5600;
		public override int Height => 1000;
		public override bool ShouldSave => true;
		public override bool NormalUpdates => true;
		public override List<GenPass> Tasks => new() { new FarShoresGen() };
		public override void OnLoad() { Main.dayTime = true; Main.time = 27000; }
	}
}
