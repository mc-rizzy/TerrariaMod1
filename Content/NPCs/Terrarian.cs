// using ExampleMod.Content.Biomes;
// using ExampleMod.Content.EmoteBubbles;
// using ExampleMod.Content.Items;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.IO;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.UI;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.ModLoader.Utilities;
using Terrarians.Helper;
using static Terrarians.Helper.HouseBlueprint;
using static Terrarians.Helper.TerrarianRig;

using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;


namespace Terrarians.Content.NPCs{
	public class Terrarian : ModNPC{
        public Dictionary<string, int> stats = new Dictionary<string, int>
        {
            {"physical", Random.Shared.Next(1, 11)},
            {"intelligence", Random.Shared.Next(1, 11)},
            {"wealth", Random.Shared.Next(1, 11)},
        };
        
        public enum TerrarianClass { Melee, Magic, Ranger, Summoner, Builder, Miner }
        public TerrarianClass PreferredClass { get; private set; }
        public int Money { get; set; }
        public string[] nameBank = {"Ailany","Julieanna","Maeve","Esme","Isolde","Mabel","Daphne","Isla","Freya","Lucy","Clara","Amy","Eloise","Seraphina","Phoebe","Tracey","Deenie","Elowen","Claire","Riley"};
        public Item[] Inventory = new Item[100];
        string CurrentMode = "ArchitectHouse1";
        private int checkTimer = 0;
        private int stuckTimer = 0;
        
        public float Intelligence { get; private set; }
        public float Wealth { get; private set; }
        public float Physical { get; private set; }
        public float Social { get; private set; }
        public bool HasHome { get; private set; }
        public Vector2 HomePosition { get; private set; }
        public List<Item> TradeItems { get; private set; } = new List<Item>();
        public List<Item> TradeInputs { get; private set; } = new List<Item>();
        
        private AnimationData currentAnim;
        private int currentFrameIndex = 0;
        private float frameTimer = 0f;
        // Cache of loaded textures so we aren't loading them every frame
        private Dictionary<LimbID, Texture2D> textureCache = new Dictionary<LimbID, Texture2D>();



        private Helper.BlueprintData houseData;

        public override void SetDefaults() {
			NPC.width = 18;
			NPC.height = 40;
            NPC.HitSound = SoundID.NPCHit1;
			NPC.DeathSound = SoundID.NPCDeath2;
            NPC.townNPC = false; 
            NPC.friendly = true;
            NPC.aiStyle = -1; // Custom AI
            NPC.noGravity = false;

			NPC.damage = stats["physical"] + Random.Shared.Next(stats["physical"]);
			NPC.defense = stats["physical"] + Random.Shared.Next(stats["physical"]);
            NPC.life = 100 + (20 * stats["physical"]);
			NPC.lifeMax = 100 + (20 * stats["physical"]);
            NPC.lifeRegen = 1 + stats["physical"] + Random.Shared.Next(stats["physical"]); //Life regen every 2 seconds
			NPC.knockBackResist = 0.05f * stats["physical"];
			
			NPC.value = 60f * stats["wealth"] * stats["wealth"];

            NPC.GivenName = nameBank[Random.Shared.Next(nameBank.Length)];
            
            // Determine Preferred Class based on stats
            int totalStats = stats["physical"] + stats["intelligence"] + stats["wealth"];
            if (stats["physical"] > stats["intelligence"] && stats["physical"] > stats["wealth"])
                PreferredClass = TerrarianClass.Melee;
            else if (stats["intelligence"] > stats["physical"] && stats["intelligence"] > stats["wealth"])
                PreferredClass = TerrarianClass.Magic;
            else if (stats["wealth"] > stats["physical"] && stats["wealth"] > stats["intelligence"])
                PreferredClass = TerrarianClass.Miner;
            else
                PreferredClass = TerrarianClass.Builder;

            Money = stats["wealth"] * 10;
            Intelligence = stats["intelligence"];
            Wealth = stats["wealth"];
            Physical = stats["physical"];
            Social = stats["intelligence"] * 0.5f + stats["wealth"] * 0.5f;

            for (int i = 0; i < Inventory.Length; i++) {
                Inventory[i] = new Item();
                Inventory[i].TurnToAir(); // Set to completely empty/air
            }
            // Load textures once during initialization
            foreach (var kvp in TerrarianRig.Rig){
                textureCache[kvp.Key] = ModContent.Request<Texture2D>(kvp.Value.TexturePath).Value;
            }

            string relativePath = "Assets/Animations/IdleAnimation.json";

            if (Mod.FileExists(relativePath)) {
                try {
                    using (Stream stream = Mod.GetFileStream(relativePath)) {
                        using (StreamReader reader = new StreamReader(stream, Encoding.UTF8)) {
                            string jsonContent = reader.ReadToEnd();
                            currentAnim = JsonConvert.DeserializeObject<AnimationData>(jsonContent);
                        }
                    }
                } catch (System.Exception ex) {
                    Mod.Logger.Error($"Failed to load animation JSON at {relativePath}: " + ex.Message);
                }
            } else {
                Mod.Logger.Warn($"File not found in the compiled mod package: {relativePath}");
            }
        }


        public override bool CheckActive() { //prevent despawn
            return false; 
        }

        public override bool? CanBeHitByItem(Player player, Item item) {
            return true; 
        }

        // Allows the player to hit this NPC with projectiles (arrows, magic, bullets)
        public override bool? CanBeHitByProjectile(Projectile projectile) {
            // Only let it take damage if the projectile belongs to a player
            if (projectile.friendly && !projectile.hostile) {
                return true;
            }
            return null; // Return null to let standard vanilla logic handle enemy projectiles hitting it
        }
        private void handleFrames(){
            if (currentAnim == null || currentAnim.Frames.Count == 0) return;

            // Advance animation timer
            frameTimer += (float)Main.GameUpdateCount / 60f; // Simplified seconds tracking
            AnimFrame currentFrame = currentAnim.Frames[currentFrameIndex];

            if (frameTimer >= currentFrame.durationToNextFrame)
            {
                frameTimer = 0f;
                currentFrameIndex++;
                if (currentFrameIndex >= currentAnim.Frames.Count)
                    currentFrameIndex = 0; // Loop animation
            }
        }
        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor){
            if (currentAnim == null) {
                Texture2D debugTex = Terraria.GameContent.TextureAssets.MagicPixel.Value;
                spriteBatch.Draw(debugTex, NPC.Center - screenPos - new Vector2(9, 20), new Rectangle(0,0,18,40), Color.Red);
                return false;
            }

            AnimFrame frameA = currentAnim.Frames[currentFrameIndex];
            AnimFrame frameB = currentAnim.Frames[(currentFrameIndex + 1) % currentAnim.Frames.Count];
            
            // Calculate interpolation factor (0.0 to 1.0)
            float t = frameTimer / frameA.durationToNextFrame;
            t = ApplyEasing(t, frameA.smoothing);

            // Track absolute transformations calculated this frame
            Dictionary<LimbID, Vector2> absolutePositions = new Dictionary<LimbID, Vector2>();
            Dictionary<LimbID, float> absoluteRotations = new Dictionary<LimbID, float>();

            // This list will store limbs temporarily so we can sort them by depth before rendering
            List<DrawCommand> drawQueue = new List<DrawCommand>();
            // IMPORTANT: We must process limbs from Root outwards. 
            // Enums cast to int happen to be in safe order (Root -> Torso -> Limbs), but for safety you should normally sort by hierarchy depth.
            
            foreach (LimbID limbId in Enum.GetValues(typeof(LimbID)))
            {
                LimbDef def = TerrarianRig.Rig[limbId];
                
                // 1. Get Interpolated Local Transforms
                Vector2 localOffset = Vector2.Zero;
                float localRotation = 0f;
                int interpolatedZIndex = 0;

                string key = limbId.ToString(); // Assumes JSON keys match Enum exactly (e.g. "LowerTorso")
                
                if (frameA.vectors.ContainsKey(key) && frameB.vectors.ContainsKey(key))
                {
                    TransformData vecA = frameA.vectors[key];
                    TransformData vecB = frameB.vectors[key];

                    // Interpolate Positions
                    float posX = MathHelper.Lerp(vecA.positionX, vecB.positionX, t);
                    float posY = MathHelper.Lerp(vecA.positionY, vecB.positionY, t);
                    localOffset = new Vector2(posX, posY);

                    // Interpolate Rotations (Degrees to Radians)
                    float rotA = MathHelper.ToRadians(vecA.rotation) * (vecA.rotatingDirection == "counterclockwise" ? -1 : 1);
                    float rotB = MathHelper.ToRadians(vecB.rotation) * (vecB.rotatingDirection == "counterclockwise" ? -1 : 1);
                    localRotation = MathHelper.Lerp(rotA, rotB, t);

                    // Z-index step-snaps or uses frame A's index to prevent messy mid-interpolation clipping
                    interpolatedZIndex = t < 0.5f ? vecA.zIndex : vecB.zIndex;
                }

                // 2. Calculate Absolute Transforms (Forward Kinematics)
                if (def.Parent == null) 
                {
                    // Root Object
                    absolutePositions[limbId] = NPC.Center - screenPos + localOffset;
                    absoluteRotations[limbId] = localRotation;
                }
                else
                {
                    // Child Object
                    LimbID parentId = def.Parent.Value;
                    LimbDef parentDef = TerrarianRig.Rig[parentId];

                    float parentAbsRot = absoluteRotations[parentId];
                    Vector2 parentAbsPos = absolutePositions[parentId];

                    // The magical structural math: 
                    // Child local position = Parent's Pivot2 - Parent's Pivot1. 
                    // We rotate this gap by the Parent's absolute rotation, then add our custom animation offset!
                    Vector2 jointGap = parentDef.Pivot2 - parentDef.Pivot1;
                    Vector2 rotatedOffset = (jointGap + localOffset).RotatedBy(parentAbsRot);

                    absolutePositions[limbId] = parentAbsPos + rotatedOffset;
                    absoluteRotations[limbId] = parentAbsRot + localRotation;
                }

                // Instead of drawing right now, we queue it up!
                drawQueue.Add(new DrawCommand(limbId, absolutePositions[limbId], absoluteRotations[limbId], interpolatedZIndex));
                
            }

            // MAGIC LAYER STEP: Sort items by Z-Index (Lowest zIndex draws first/at the back, Highest draws last/on top)
            drawQueue.Sort((a, b) => a.ZIndex.CompareTo(b.ZIndex));
            
            // 3. Draw the Limb
            SpriteEffects effects = NPC.direction < 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
            
            // 1. End Terraria's current batch
            spriteBatch.End();
            spriteBatch.Begin(
                SpriteSortMode.Deferred, 
                BlendState.AlphaBlend, 
                SamplerState.PointClamp, // <--- THIS FORCES CRISP PIXELS
                DepthStencilState.None, 
                RasterizerState.CullCounterClockwise, 
                null, 
                Main.GameViewMatrix.TransformationMatrix // Keeps it aligned with the game world zoom
            );
        
            foreach (var command in drawQueue){
                spriteBatch.Draw(
                    textureCache[command.LimbId], 
                    command.Position, 
                    null, 
                    drawColor, 
                    command.Rotation, 
                    TerrarianRig.Rig[command.LimbId].Pivot1, 
                    NPC.scale, 
                    effects, 
                    0f
                );
            }

            spriteBatch.End();

            // 5. Restart Terraria's batch exactly how it expects it so the game can finish drawing
            spriteBatch.Begin(
                SpriteSortMode.Deferred, 
                BlendState.AlphaBlend, 
                Main.DefaultSamplerState, // Puts Terraria back to its default state
                DepthStencilState.None, 
                RasterizerState.CullCounterClockwise, 
                null, 
                Main.GameViewMatrix.TransformationMatrix
            );

            return false;
        }
        public override void FindFrame(int frameHeight) {
            NPC.spriteDirection = NPC.direction;
            NPC.frameCounter++; 

            if (NPC.frameCounter >= 8) {
                NPC.frameCounter = 0;
                NPC.frame.Y += frameHeight;
                
                // CRITICAL: Make sure this number matches your frame count.
                // If you have 4 frames, the maximum Y offset allowed is 3 * frameHeight.
                // The moment it hits 4 * frameHeight, it must snap back to 0.
                if (NPC.frame.Y >= 4 * frameHeight) {
                    NPC.frame.Y = 0; 
                }
            }
        }
        // public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor) {
        //     Texture2D texture = TextureAssets.Npc[NPC.type].Value;
        //     Rectangle sourceRectangle = NPC.frame;
        //     Vector2 origin = new Vector2(sourceRectangle.Width / 2f, sourceRectangle.Height / 2f);
        //     Vector2 drawPosition = NPC.Bottom - screenPos;
        //     drawPosition.Y -= (NPC.height / 2f);

        //     float hdScale = 1/18.0f; 
        //     SpriteEffects effects = NPC.spriteDirection == -1 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;

        //     // --- CRISP HD RENDERING FIX ---
        //     // End the current drawing pass so we can alter the pixel configuration rules
        //     spriteBatch.End();
            
        //     // Restart the pass using SamplerState.PointClamp. 
        //     // This removes the blur and forces sharp, crisp pixel boundaries!
        //     spriteBatch.Begin(
        //         SpriteSortMode.Deferred, 
        //         BlendState.AlphaBlend, 
        //         SamplerState.PointClamp, // <--- The magic setting
        //         DepthStencilState.None, 
        //         RasterizerState.CullCounterClockwise, 
        //         null, 
        //         Main.GameViewMatrix.TransformationMatrix
        //     );

        //     // Draw the NPC asset
        //     spriteBatch.Draw(texture, drawPosition, sourceRectangle, drawColor, NPC.rotation, origin, hdScale, effects, 0f);

        //     // Reset the SpriteBatch back to default settings so we don't mess up other mods drawing after us
        //     spriteBatch.End();
        //     spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, RasterizerState.CullCounterClockwise, null, Main.GameViewMatrix.TransformationMatrix);

        //     return false; 
        // }

		public override void OnKill() {
            for (int i = 0; i < Inventory.Length; i++) {
                Item itemToDrop = Inventory[i];

                // Make sure the slot actually contains a real item and isn't just empty air
                if (itemToDrop != null && !itemToDrop.IsAir && itemToDrop.stack > 0) {
                    
                    // Spawn the item on the ground where the NPC died
                    // Arguments: Source, Position X, Position Y, Width, Height, Item Type, Stack Size
                    int itemIndex = Item.NewItem(
                        NPC.GetSource_Death(), 
                        (int)NPC.position.X, 
                        (int)NPC.position.Y, 
                        NPC.width, 
                        NPC.height, 
                        itemToDrop.type, 
                        itemToDrop.stack
                    );

                    // Multiplayer safety: If this is running on a server, 
                    // broadcast a packet so all clients see the item drop on the ground
                    if (Main.netMode == NetmodeID.Server && itemIndex < Main.maxItems) {
                        NetMessage.SendData(MessageID.SyncItem, -1, -1, null, itemIndex);
                    }

                    // Turn the slot back into air to cleanly empty the inventory
                    Inventory[i].TurnToAir();
                }
            }
        }














        private void detectWallJump(){
            // if (Main.netMode != NetmodeID.Server) {
            //     if (Main.GameUpdateCount % 60 == 0) {
            //         Main.NewText($"Velocity X: {System.Math.Abs(NPC.oldVelocity.X)}", 255, 100, 100);
            //     }
            // }

            if (NPC.collideX) {
                stuckTimer++;

                if (stuckTimer == 1 && NPC.velocity.Y == 0f) {
                    NPC.velocity.Y = -5.5f; 
                }else if (stuckTimer >= 60) {
                    NPC.direction *= -1; 
                    NPC.velocity.X = NPC.direction * 2f;
                    stuckTimer = 0;
                }
            }else {
                stuckTimer = 0;
            }
        }

        
        public override void AI() {
            int timer = Main.GameUpdateCount % 60;

            // 1. Basic Movement & Survival
            if (NPC.velocity.Y > 0.1f && NPC.position.Y > NPC.lootPosition.Y) {
                NPC.velocity.Y = -0.5f;
            }

            // 2. Intelligence-based Behavior
            if (timer == 0) {
                if (Random.Shared.NextDouble() < 0.1) {
                    // Logic for planning could go here
                }
            }

            // 3. Trading Logic
            if (NPC.position.DistanceTo(Player.position) < 100f && Player.noPause) {
                if (timer > 30 && timer < 40) {
                    // Show trade UI or interaction
                }
            }

            // 4. Economy & Work
            if (Money < 100 && !HasHome) {
                if (Random.Shared.NextDouble() < 0.05) {
                    Money += 1;
                }
            }

            // 5. Home Building Logic
            if (!HasHome && Random.Shared.NextDouble() < 0.01) {
                // Try to find a place to build
            }

            // 6. Class-based behavior
            switch (PreferredClass) {
                case TerrarianClass.Miner:
                    // Occasionally mine nearby ores
                    break;
                case TerrarianClass.Builder:
                    // Occasionally "work" on their house
                    break;
                case TerrarianClass.Melee:
                    // More aggressive/protective
                    break;
                case TerrarianClass.Magic:
                    // More "studious"
                    break;
                case TerrarianClass.Ranger:
                    // More "scout-like"
                    break;
                case TerrarianClass.Summoner:
                    // More "spiritual"
                    break;
            }
        }

        public override bool InteractWith(Player player) {
            if (Player.noPause) {
                if (NPC.position.DistanceTo(Player.position) < 100f) {
                    if (Player.item != null && Player.item.type == 1) { // Example: Wood
                        if (Money >= 10) {
                            Money -= 10;
                            // Give something back
                            // Player.item.stack++;
                            return true;
                        }
                    }
                }
            }
            return false;
        }
        private bool ScanFlatLand(int outward, int landWidth, float maxAllowedAverageSlope = 0.4f) {
            int startTileX = (int)(NPC.Center.X / 16);
            int currentGroundY = (int)(NPC.Bottom.Y / 16);
            int scanStartX = startTileX + (NPC.direction * outward);

            // Array to hold the found surface Y-coordinate for each column in our scan width
            int[] surfaceHeights = new int[landWidth];

            // --- STEP 1: SCAN EACH COLUMN TO FIND THE REAL SURFACE ---
            for (int offsetX = 0; offsetX < landWidth; offsetX++) {
                int currentX = scanStartX + offsetX;

                if (currentX < 0 || currentX >= Main.maxTilesX) return false;

                bool foundSurfaceForColumn = false;

                // EXPANDED: Search 15 blocks up and 15 blocks down to make absolutely sure 
                // we catch the ground layer even if the NPC is jumping or walking down a slope.
                for (int checkY = currentGroundY - 15; checkY <= currentGroundY + 15; checkY++) {
                    if (checkY < 0 || checkY >= Main.maxTilesY) continue;

                    Tile floorTile = Main.tile[currentX, checkY];
                    Tile space1 = Main.tile[currentX, checkY - 1]; // Lower body
                    Tile space2 = Main.tile[currentX, checkY - 2]; // Upper body
                    Tile space3 = Main.tile[currentX, checkY - 3]; // Head

                    // Floor must be real and solid ground
                    bool isFloorSolid = floorTile.HasTile && Main.tileSolid[floorTile.TileType] && !Main.tileSolidTop[floorTile.TileType];
                    
                    // SMART CHECK: Space is clear if there is no tile, OR if the tile inside it is NOT solid (like grass, air, torches, plants)
                    bool hasStandRoom = (!space1.HasTile || !Main.tileSolid[space1.TileType]) && 
                                        (!space2.HasTile || !Main.tileSolid[space2.TileType]) && 
                                        (!space3.HasTile || !Main.tileSolid[space3.TileType]);

                    if (isFloorSolid && hasStandRoom) {
                        surfaceHeights[offsetX] = checkY;
                        foundSurfaceForColumn = true;

                        // Debug: Spawn green dust on successfully mapped columns
                        Dust.NewDust(new Vector2(currentX * 16, checkY * 16), 16, 16, Terraria.ID.DustID.GreenMoss);
                        break; 
                    }
                }

                if (!foundSurfaceForColumn) {
                    // If it still fails, this will tell you exactly where the breakdown is happening
                    Main.NewText($"[SCAN FAIL] Column {offsetX} failed at Grid X: {currentX}", 255, 100, 100);
                    return false;
                }
            }

        // --- STEP 2: CALCULATE MIN, MAX, AND INDIVIDUAL HOPS (OUTLIERS) ---
            int highestPointY = int.MaxValue; // Rememember: lower number = physically higher in sky
            int lowestPointY = int.MinValue;  // higher number = physically deeper underground
            float totalSlopeChanges = 0f;
            bool containsJaggedOutlier = false;

            for (int i = 0; i < landWidth; i++) {
                // Track absolute highest and lowest coordinates found in this segment
                if (surfaceHeights[i] < highestPointY) highestPointY = surfaceHeights[i];
                if (surfaceHeights[i] > lowestPointY) lowestPointY = surfaceHeights[i];

                // Analyze individual height hops between consecutive columns
                if (i < landWidth - 1) {
                    int heightDifference = System.Math.Abs(surfaceHeights[i + 1] - surfaceHeights[i]);
                    totalSlopeChanges += heightDifference;

                    // CRITICAL OUTLIER CHECK: 
                    // If the height difference between TWO adjacent blocks is greater than 1 tile,
                    // it's a jagged spike, cliff wall, or deep pothole. Reject it immediately!
                    if (heightDifference > 1) {
                        containsJaggedOutlier = true;
                    }
                }
            }

            // Calculate total height variation across the entire scanned zone
            int totalHeightSpread = lowestPointY - highestPointY; 

            // Calculate average slope across the segments
            float averageSlope = totalSlopeChanges / (landWidth - 1);

            // --- STEP 3: DEBUG LOGGING & EXTRA STRICT VALIDATION ---
            // if (Main.GameUpdateCount % 30 == 0) {
                Main.NewText($"[Terrain Stats] Width: {landWidth} Total Height Spread: {totalHeightSpread} tiles");
                Main.NewText($"Avg Slope: {averageSlope:F2} | Has Jagged Outlier: {containsJaggedOutlier}");
            // }

            // FAIL CRITERIA 1: It has a sharp, jagged 2+ block outlier spike or drop
            if (containsJaggedOutlier) {
                // Optional: Main.NewText("Rejected: Contains jagged terrain spikes.", 255, 100, 100);
                return false;
            }

            // FAIL CRITERIA 2: The entire plot as a whole slopes too steeply or has too much vertical variance
            // For example, if a 10-block area changes total height by more than 3 blocks max, it's too uneven.
            if (totalHeightSpread > 3) {
                return false;
            }

            // SUCCESS: The average slope is low AND there are no sudden sharp jagged vertical walls
            if (averageSlope <= maxAllowedAverageSlope) {
                Main.NewText("Found a perfectly smooth, naturally rolling build plot!", 0, 255, 0);
                return true;
            }

            return false;
        }







        // Scans a 20x20 tile box around the NPC for a tree trunk
        private Point? FindNearbyTree() {
            int currentTileX = (int)(NPC.Center.X / 16);
            int currentTileY = (int)(NPC.Center.Y / 16);

            for (int x = currentTileX - 10; x < currentTileX + 10; x++) {
                for (int y = currentTileY - 10; y < currentTileY + 10; y++) {
                    Tile tile = Main.tile[x, y];
                    // TileID.Trees represents standard forest tree wood blocks
                    if (tile.HasTile && tile.TileType == TileID.Trees) {
                        return new Point(x, y);
                    }
                }
            }
            return null;
        }



        private void TryToPickUpItems() {
            // Loop through every single item currently lying on the ground in the world
            for (int i = 0; i < Main.maxItems; i++) {
                Item worldItem = Main.item[i];

                // Only look at the item if it actually exists and isn't already being picked up
                if (worldItem.active && worldItem.stack > 0) {
                    
                    // Check if the NPC's body hitbox touches the item's hitbox on the ground
                    if (NPC.Hitbox.Intersects(worldItem.Hitbox)) {
                        
                        // Try to find a home for it in our inventory array
                        if (AddItemToInventory(worldItem)) {
                            
                            // Visual & Audio effects: Play the standard item pickup sound
                            Terraria.Audio.SoundEngine.PlaySound(SoundID.Grab, NPC.position);
                            
                            // Create a combat text popup above the NPC showing what they grabbed
                            CombatText.NewText(NPC.getRect(), Color.GreenYellow, $"+{worldItem.stack} {worldItem.Name}");

                            // Erase the item from the ground since the NPC now owns it
                            worldItem.TurnToAir();
                            worldItem.active = false;
                            
                            // Sync the item disappearing in multiplayer
                            if (Main.netMode == NetmodeID.Server) {
                                NetMessage.SendData(MessageID.SyncItem, -1, -1, null, i);
                            }
                            
                            break; // Exit the loop early for this frame
                        }
                    }
                }
            }
        }

        // 3. INVENTORY MANAGEMENT HELPER
        // Returns true if the item successfully fit into the inventory
        private bool AddItemToInventory(Item itemToPickup) {
            // FIRST PASS: Check if we already have this item type and can stack it
            for (int i = 0; i < Inventory.Length; i++) {
                if (Inventory[i].type == itemToPickup.type && Inventory[i].stack < Inventory[i].maxStack) {
                    
                    // Add to the existing stack
                    Inventory[i].stack += itemToPickup.stack;
                    return true;
                }
            }

            // SECOND PASS: If it's a new item, find the first completely empty slot
            for (int i = 0; i < Inventory.Length; i++) {
                if (Inventory[i].IsAir) {
                    
                    // Clone the item directly into our slot
                    Inventory[i] = itemToPickup.Clone();
                    return true;
                }
            }

            // Inventory is completely full!
            return false;
        }




	}
}