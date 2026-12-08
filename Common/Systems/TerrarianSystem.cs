using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terrarians.Common.AI;
using Terrarians.Content.NPCs;

namespace Terrarians.Common.Systems
{
	/// <summary>
	/// Saves Terrarians with the world. Loading only queues the data: NPCs can't be spawned reliably
	/// inside LoadWorldData (the world isn't running yet), so they're spawned on the first world tick.
	/// </summary>
	public class TerrarianSystem : ModSystem
	{
		List<TagCompound> pending = new();

		public override void ClearWorld() { pending.Clear(); HomeRegistry.Clear(); }

		public override void SaveWorldData(TagCompound tag)
		{
			var list = new List<TagCompound>();
			foreach (NPC npc in Main.npc)
				if (npc.active && npc.ModNPC is Terrarian t) list.Add(t.SaveState());
			tag["terrarians"] = list;
		}

		public override void LoadWorldData(TagCompound tag) => pending = tag.GetList<TagCompound>("terrarians").ToList();

		public override void PostUpdateWorld()
		{
			if (pending.Count == 0 || Main.netMode == NetmodeID.MultiplayerClient) return;

			foreach (TagCompound data in pending)
			{
				float x = data.GetFloat("x"), y = data.GetFloat("y");
				int i = NPC.NewNPC(new EntitySource_WorldEvent(), (int)x, (int)y, ModContent.NPCType<Terrarian>());
				if (i >= Main.maxNPCs) continue;

				NPC npc = Main.npc[i];
				npc.position.X = x;
				npc.position.Y = y;
				if (npc.ModNPC is Terrarian t) t.LoadState(data);
				npc.netUpdate = true;
			}
			pending.Clear();
		}
	}
}
