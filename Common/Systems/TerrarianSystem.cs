using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terrarians.Content.NPCs;

namespace Terrarians.Common.Systems
{
    public class TerrarianSystem : ModSystem
    {
        public override void SaveWorldData(TagCompound tag) {
            // We will create a list of data packages (TagCompounds), one for each NPC found
            var savedNPCDataList = new List<TagCompound>();

            for (int i = 0; i < Main.maxNPCs; i++) {
                NPC npc = Main.npc[i];
                
                // Find our custom inventory NPC
                if (npc.active && npc.ModNPC is Terrarian inventoryNPC) {
                    TagCompound npcData = new TagCompound();
                    
                    // 1. Save the NPC's position
                    npcData["Position"] = npc.position;

                    // 2. Save the NPC's inventory slots
                    var savedItemsList = new List<TagCompound>();
                    for (int slot = 0; slot < inventoryNPC.Inventory.Length; slot++) {
                        // ItemIO.Save converts a Terraria Item into a saveable TagCompound
                        TagCompound itemTag = ItemIO.Save(inventoryNPC.Inventory[slot]);
                        savedItemsList.Add(itemTag);
                    }
                    npcData["Inventory"] = savedItemsList;

                    // Add this NPC's package to our main list
                    savedNPCDataList.Add(npcData);
                }
            }

            // Save the entire list to the world file
            if (savedNPCDataList.Count > 0) {
                tag["MyPersistentNPCs"] = savedNPCDataList;
            }
        }

        public override void LoadWorldData(TagCompound tag) {
            // Check if our custom save data exists in the world file
            if (tag.ContainsKey("MyPersistentNPCs")) {
                var savedNPCDataList = tag.GetList<TagCompound>("MyPersistentNPCs");

                foreach (TagCompound npcData in savedNPCDataList) {
                    // 1. Load the position and spawn a blank NPC there
                    Vector2 pos = npcData.Get<Vector2>("Position");
                    int npcIndex = NPC.NewNPC(null, (int)pos.X, (int)pos.Y, ModContent.NPCType<Terrarian>());
                    
                    if (npcIndex < Main.maxNPCs) {
                        NPC spawnedNPC = Main.npc[npcIndex];
                        spawnedNPC.position = pos;

                        // 2. Load the inventory back into the spawned NPC
                        if (spawnedNPC.ModNPC is Terrarian inventoryNPC && npcData.ContainsKey("Inventory")) {
                            var savedItemsList = npcData.GetList<TagCompound>("Inventory");

                            // Loop through the saved items and load them into the array slots
                            for (int slot = 0; slot < inventoryNPC.Inventory.Length; slot++) {
                                if (slot < savedItemsList.Count) {
                                    // ItemIO.Load reconstructs the actual Terraria Item from the tag
                                    inventoryNPC.Inventory[slot] = ItemIO.Load(savedItemsList[slot]);
                                }
                            }
                        }
                    }
                }
            }
        }
    }
}