using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using System;
using System.Linq;
using System.Collections;

namespace Terrarians.Helper{
    // A tiny data package containing a tile coordinate and what block type belongs there
    public struct BlueprintTile {
        public int RelativeX;
        public int RelativeY;
        public ushort TileID;
        public int Style;

        public BlueprintTile(int rx, int ry, ushort tileID, int style = 0) {
            RelativeX = rx;
            RelativeY = ry;
            TileID = tileID;
            Style = style;
        }
    }

    public struct BlueprintData {
        public int totalWidth;
        public int totalHeight;
        public List<BlueprintTile> tileGrid;
        public List<(int, int, int)> mockGrid;
        public int buildX;
        public int buildY;
    }

    public struct roomData {
        public List<(int, int, int)> mockBlueprint;
        public int width;
        public int height;
    }

    public static class HouseBlueprint
    {
        // This generates a list of relative structural commands for a simple 6x5 wooden house box
        const int floorHeight = 7;
        public static BlueprintData GetHouseBlueprint(string biome, string style) {
            BlueprintData data = new BlueprintData();
            var houseMockup = new List<(int, int, int)>();

            string stairLocation = Main.rand.NextBool() ? "living" : "dining";
            bool livingRoomOrKitchenDoor = (Random.Shared.NextDouble() < 0.5);

            ArrayList neededRooms = new ArrayList{
                "living",
                "kitchen",
                "bath",
                "stairs",
                "dining"
            };

            int currentX = 0;
            int currentY = 0;
            int floor = 0;
            string currentRoom = Main.rand.NextBool() ? "living" : "kitchen";

            for(int l = 0; l < 100; l++){
                roomData room;
                room = formRoom(currentX, currentY, 1, currentRoom);
                houseMockup.AddRange(room.mockBlueprint);
                try{neededRooms.Remove(currentRoom);}catch{}

                if(floor == 0){
                    data.totalWidth+=room.width;
                    currentX+=room.width;
                    if(data.totalHeight == 0) data.totalHeight += room.height;
                }

                bool nextRoomChosen = false;
                if(currentRoom == "living"){
                    if(floor == 0){
                        if(stairLocation == "living" && neededRooms.Contains("stairs")){
                            currentRoom = "stairs";
                            nextRoomChosen = true;
                        }
                    }
                }else if(currentRoom == "bed"){
                }else if(currentRoom == "kitchen"){
                    if(floor == 0){
                        if(neededRooms.Contains("dining")){
                            currentRoom = "dining";
                            nextRoomChosen = true;
                        }
                    }
                }else if(currentRoom == "dining"){
                    if(floor == 0){
                        if(neededRooms.Contains("kitchen")){
                            currentRoom = "kitchen";
                            nextRoomChosen = true;
                        }else if(stairLocation == "dining" && neededRooms.Contains("stairs")){
                            currentRoom = "stairs";
                            nextRoomChosen = true;
                        }
                    }
                }else if(currentRoom == "bath"){
                }

                if (!nextRoomChosen){
                    if(Random.Shared.Next(1,5) == 1){ //1 in 4 chance of getting non-necessary room
                        currentRoom = "bed";
                    }else{
                        if(neededRooms.Count == 0) break;
                        currentRoom = (string)neededRooms[Random.Shared.Next(neededRooms.Count)];
                    }
                }
            }

            

            





            
            

            // housePlan.Add(new BlueprintTile(x, y, TileID.Platforms));
            

            data.tileGrid = houseMockup.Select(t => new BlueprintTile(
                t.Item1, // your x
                t.Item2, // your y
                t.Item3 switch {
                    0 => TileID.WoodBlock,
                    1 => TileID.Platforms,
                    2 => TileID.WoodBlock,
                    3 => TileID.Stone,

                    10 => TileID.LihzahrdFurnace,  //living
                    11 => TileID.Tables,  //dining
                    12 => TileID.Beds,  //bed
                    13 => TileID.CookingPots,  //kitchen
                    14 => TileID.Toilets,  //bath
                    15 => TileID.Platforms,  //stairs
                    _ => TileID.Dirt // The default fallback if it doesn't match 1, 2, or 3
                }
            )).ToList();
            
            return data;
        }

        private static roomData formRoom(int currentX, int currentY, int currentDirection, string roomType){
            var room = new roomData();
            room.mockBlueprint = new List<(int, int, int)>();

            room.height = 7;
            if(roomType == "living"){
                room.width = Random.Shared.Next(12, 25);
            }else if (roomType == "dining"){
                room.width = Random.Shared.Next(12, 25);
            }else if (roomType == "bed"){
                room.width = Random.Shared.Next(12, 25);
            }else if (roomType == "kitchen"){
                room.width = Random.Shared.Next(12, 25);
            }else if (roomType == "bath"){
                room.width = Random.Shared.Next(18, 25);
            }else if (roomType == "stairs"){
                room.width = Random.Shared.Next(room.height+4, room.height+10);
            }

            //WALLS
            for(int i = 0; i < room.width; i++){
                room.mockBlueprint.Add((currentX+(i*currentDirection), currentY, 0));
                room.mockBlueprint.Add((currentX+(i*currentDirection), currentY-room.height, 0));
            }
            for(int i = 0; i < room.height+1; i++){
                if(i == 1 || i == 2 || i == 3) continue;
                room.mockBlueprint.Add((currentX, currentY-(i*currentDirection), 0));
                room.mockBlueprint.Add((currentX+room.width, currentY-(i*currentDirection), 0));
            }

            //DECOR
            if(roomType == "living"){
                room.mockBlueprint.Add((currentX+(int)(room.width/2), currentY-1, 10));
            }else if (roomType == "dining"){
                room.mockBlueprint.Add((currentX+(int)(room.width/2), currentY-1, 11));
            }else if (roomType == "bed"){
                room.mockBlueprint.Add((currentX+(int)(room.width/2), currentY-1, 12));
            }else if (roomType == "kitchen"){
                room.mockBlueprint.Add((currentX+(int)(room.width/2), currentY-1, 13));
            }else if (roomType == "bath"){
                room.mockBlueprint.Add((currentX+(int)(room.width/2), currentY-1, 14));
            }else if (roomType == "stairs"){
                room.mockBlueprint.Add((currentX+(int)(room.width/2), currentY-1, 15));
            }
            
            return room;
        }















        public static void buildHouse(BlueprintData data){
            Main.NewText("Building.", 255, 100, 100);
            foreach (BlueprintTile tile in data.tileGrid){
                WorldGen.PlaceTile(data.buildX+tile.RelativeX, data.buildY+tile.RelativeY, tile.TileID, mute: false, forced: true, style: 0);
                if (Main.netMode == NetmodeID.Server) { 
                    // NetMessage.SendTileSquare parameters: Player ID to ignore (-1 for all), X, Y, Size of square area
                    NetMessage.SendTileSquare(-1, tile.RelativeX, tile.RelativeY, 1);
                }
            }                
        }

        public static void ClearTrees(int buildStartX, int buildStartY, int buildWidth){
            // LOOP 1: CLEAR THE AIRSPACE (Chop down trees first)
            for (int offsetX = 0; offsetX < buildWidth; offsetX++) {
                int targetX = buildStartX + offsetX;
                
                // We look exactly 1 tile above the ground floor to see if a tree trunk base sits here
                int targetY = buildStartY - 1; 

                if (targetX < 0 || targetX >= Main.maxTilesX || targetY < 0 || targetY >= Main.maxTilesY) continue;

                Tile checkTile = Main.tile[targetX, targetY];

                // TileID.Trees (ID: 5) represents standard vanilla tree trunks
                if (checkTile.HasTile && checkTile.TileType == Terraria.ID.TileID.Trees) {
                    
                    // We need to make sure we find the absolute bottom coordinate of the trunk.
                    // If the tree grew a bit deep or uneven, we loop down 1-2 blocks to hit the root block.
                    int rootY = targetY;
                    while (rootY < Main.maxTilesY && Main.tile[targetX, rootY].TileType == Terraria.ID.TileID.Trees) {
                        rootY++;
                    }
                    rootY--; // Step back up 1 tile to target the exact base wood tile sitting on the grass

                    // KillTile parameters: X, Y, fail (false means break it fully), effectOnly (false), noItem (false means drop wood items)
                    // Running this on the base tile causes the entire tree above it to collapse naturally!
                    WorldGen.KillTile(targetX, rootY, fail: false, effectOnly: false, noItem: false);

                    // Sync the tile destruction across the network if on a server
                    if (Main.netMode == NetmodeID.Server) {
                        NetMessage.SendData(Terraria.ID.MessageID.TileManipulation, -1, -1, null, 0, targetX, rootY);
                    }

                    Main.NewText("Terrarian chopped down a tree in the path!", 255, 180, 50);
                }
            }
        }

        public static void ClearArea(int startX, int startY, int width, int height) {
            // We loop from the bottom ground layer UPWARDS into the sky
            for (int offsetX = 0; offsetX < width; offsetX++) {
                for (int offsetY = 0; offsetY < height; offsetY++) {
                    int targetX = startX + offsetX;
                    // Subtracting offsetY moves up into the sky from the ground level
                    int targetY = startY - offsetY; 

                    // Safety boundary check
                    if (targetX < 0 || targetX >= Main.maxTilesX || targetY < 0 || targetY >= Main.maxTilesY) continue;

                    Tile tile = Main.tile[targetX, targetY];

                    // If there is any block or tree segment here, clear it out
                    if (tile.HasTile) {
                        
                        // Special check: If it's a tree base trunk, breaking it normally clears the top layers cleanly.
                        // Otherwise, we can just delete individual blocks.
                        bool isTree = (tile.TileType == Terraria.ID.TileID.Trees);

                        // Parameters: X, Y, fail (false means destroy), effectOnly (false), noItem (true = delete without dropping items)
                        WorldGen.KillTile(targetX, targetY, fail: false, effectOnly: false, noItem: true);
                        if (tile.WallType > WallID.None) {
                            WorldGen.KillWall(targetX, targetY, fail: false);
                        }

                        // If it was a tree, we target the base block, so tell the engine to rerun a quick balance update 
                        if (isTree) {
                            WorldGen.TreeGrowFXCheck(targetX, targetY);
                        }

                        // Sync the block destruction over multiplayer servers
                        if (Main.netMode == NetmodeID.Server) {
                            NetMessage.SendData(Terraria.ID.MessageID.TileManipulation, -1, -1, null, 0, targetX, targetY);
                        }
                    }
                }
            }
        }





    }
}