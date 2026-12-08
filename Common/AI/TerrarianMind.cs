using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terrarians.Content.NPCs;
using Terrarians.Helper;

namespace Terrarians.Common.AI
{
	/// <summary>Single-player utility AI: perceive (limited sight) -> score goals -> run the best one.</summary>
	public class TerrarianMind
	{
		const int SightTiles = 25, DarkSightTiles = 7;
		const int BuildWoodThreshold = 50, GatherWoodTarget = 80, FarmWoodCeiling = 300;
		const float ReachPx = 5f * 16f + 8f;   // building / digging / planting / mining: within 5 blocks (measured to the block's edge)
		const float ChopReachPx = 60f;

		readonly Terrarian body;
		NPC Npc => body.NPC;

		public TerrarianMemory Memory = new();
		public TerrarianGoal Goal = TerrarianGoal.Idle;
		public int TicksSinceSocial = 1800, TicksSinceHobby, TicksSinceCraft = 3600;
		public int UnderAttack;                                   // ticks remaining of "I'm being attacked"
		public bool Hunting => Goal == TerrarianGoal.Defend && UnderAttack == 0;

		int goalTimer, actionCooldown, exploreDir = 1, exploreTicks, hobbyTicks, planRetry, planFailures, fishTimer, craftTimer, benchTries, deferStreak;
		int lastLife = -1, fleeTicks, talkTicks, turnCooldown, stoneSearchTicks;
		bool flatNearby;
		Vector2 fleeFrom;
		readonly List<(Point spot, uint due)> replants = new();

		// light
		bool needsLight, hasPortableLight, lit = true;

		// approach / work state
		Point? approachTarget; int approachTicks, approachSide = 1;
		Point? chopTarget; float chopProgress, chopNeeded; int swingTimer;
		Point? breakTarget; int breakHits;

		// stuck detection
		float lastSampleX, lastSampleY; int stuckSamples, escapeTicks, escapeDir = 1; bool wantedMove;

		enum ChopResult { Working, Done, Invalid }
		enum AttackKind { Fists, Melee, Arrow, Bolt }

		public TerrarianMind(Terrarian body) { this.body = body; }

		// ============================== main loop ==============================
		public void Update()
		{
			TicksSinceSocial++;
			TicksSinceHobby++;
			TicksSinceCraft++;
			if (actionCooldown > 0) actionCooldown--;
			if (turnCooldown > 0) turnCooldown--;

			// being hurt (by anything) -> "under attack" for a few seconds
			if (lastLife < 0) lastLife = Npc.life;
			if (Npc.life < lastLife) UnderAttack = 420;
			lastLife = Npc.life;
			if (UnderAttack > 0) UnderAttack--;

			if (Main.GameUpdateCount % 30 == 0) { UpdateLight(); EnsureNotInsideBlocks(); SampleStuck(); }
			if (needsLight && hasPortableLight) Lighting.AddLight(Npc.Center, 0.9f, 0.8f, 0.55f); // torch in hand / mining helmet
			if (Main.GameUpdateCount % 20 == 0) Perceive();
			if (Main.GameUpdateCount % 10 == 0) PickUpNearbyItems();
			if (Main.GameUpdateCount % 120 == 0) MaybePlaceTorch();
			if (Main.GameUpdateCount % 3600 == 0) Memory.Regions.Fade();
			if (!body.HasHome && Main.GameUpdateCount % 300 == 0) flatNearby = HousePlanner.HasFlatPlot((int)(Npc.Center.X / 16f), (int)(Npc.Bottom.Y / 16f), 32);
			// Notice danger mid-task (goals last ~15 s, so without this a Terrarian would never react to a monster).
			if (Main.GameUpdateCount % 15 == 0 && Goal != TerrarianGoal.Defend && Goal != TerrarianGoal.Flee && !body.IsTalking && ThreatPresent()) goalTimer = 0;
			ProcessReplants();

			if (body.IsTalking) { HandleTalking(); return; }
			talkTicks = 0;

			if (escapeTicks > 0) { escapeTicks--; wantedMove = false; DoEscape(); return; }
			wantedMove = false;

			if (--goalTimer <= 0) ChooseGoal();

			bool done = Goal switch
			{
				TerrarianGoal.GatherWood => DoGatherWood(),
				TerrarianGoal.GatherStone => DoGatherStone(),
				TerrarianGoal.BuildHouse => DoBuildHouse(),
				TerrarianGoal.Socialize => DoSocialize(),
				TerrarianGoal.Hobby => DoHobby(),
				TerrarianGoal.Farm => DoFarm(),
				TerrarianGoal.Defend => DoFight(),
				TerrarianGoal.Flee => DoFlee(),
				TerrarianGoal.Craft => DoCraft(),
				TerrarianGoal.Explore => DoExplore(),
				_ => DoIdle(),
			};
			if (done) goalTimer = 0;
		}

		public void Say(string text) { if (!Main.dedServ) CombatText.NewText(Npc.getRect(), Color.LightGoldenrodYellow, text); }

		HouseStyle EffectiveStyle()
		{
			if (planFailures >= 6) return HouseStyle.Underground;               // really can't find anything: dig in
			if (planFailures >= 3 && body.HouseStyle == HouseStyle.Surface) return HouseStyle.Hillside; // no flat plot: make do
			if (planFailures < 3 && body.HouseStyle != HouseStyle.Surface && flatNearby && body.PrefersSurface) return HouseStyle.Surface; // flat, roomy land: build a normal house
			return body.HouseStyle;
		}

		bool IsCombatant => LifestyleInfo.IsCombat(body.Lifestyle);
		bool IsHunter => IsCombatant || (body.Lifestyle == Lifestyle.Explorer && body.Courage > 0.6f);
		bool IsAverse => !IsCombatant && body.Courage < 0.3f;

		void ChooseGoal()
		{
			int wood = body.CountItem(ItemID.Wood), acorns = body.CountItem(ItemID.Acorn);
			float build = 0f, gather = 0f, gatherStone = 0f, farm = 0f;

			if (!body.HasHome)
			{
				// Every house (even a burrow, which gets a framed interior) needs building material: wood, or stone for the nicer brick tier.
				bool brick = body.HouseTier == 1;
				int mat = brick ? body.CountItem(ItemID.StoneBlock) : wood;
				if (Memory.Plan != null) { if (mat > 0) build = 1f; else if (brick) gatherStone = 1f; else gather = 1f; }
				else if (mat >= (brick ? 80 : BuildWoodThreshold)) build = 1f;
				else if (brick) gatherStone = 0.9f;
				else gather = 0.9f;
			}

			bool farmer = body.Profession == Profession.WoodFarmer;
			bool canFarm = acorns > 0 || Memory.FarmSaplings.Count > 0;
			if (farmer) { if (canFarm) farm = 0.8f; else gather = Math.Max(gather, 0.7f); } // no acorns: wild trees drop them
			else if (body.Lifestyle == Lifestyle.Gardener && canFarm) farm = 0.35f;

			float social = FindOtherTerrarian() != null ? Math.Min(1f, TicksSinceSocial / 1800f) * (0.4f + body.Social / 20f) * (0.4f + body.Sociability) : 0f;
			if (body.Lifestyle == Lifestyle.Merchant) social *= 1.5f;
			float hobby = Math.Min(1f, TicksSinceHobby / 5400f) * 0.6f;
			float craft = TicksSinceCraft > 3600 && CraftWant() != 0 ? 0.5f : 0f;

			// ---- danger: fight, hunt or run, depending on class and personality ----
			bool badlyHurt = Npc.life < Npc.lifeMax * (body.Courage > 0.8f ? 0.15f : 0.3f);
			NPC foe = FindHostile(IsHunter ? 25 * 16f : 14 * 16f);
			float fight = 0f, flee = fleeTicks > 0 ? 1.5f : 0f;
			if (foe != null)
			{
				float d = Npc.Distance(foe.Center);
				if (badlyHurt || (IsAverse && (UnderAttack > 0 || d < 10 * 16f)))
				{
					flee = Math.Max(flee, 1.3f);
					fleeFrom = foe.Center;
					fleeTicks = Math.Max(fleeTicks, 240);
				}
				else if (IsHunter && Npc.life > Npc.lifeMax * 0.5f) fight = 1.2f;   // adventurers actively hunt what they see
				else if (UnderAttack > 0 || d < 4 * 16f) fight = 1.2f;                // everyone else only fights back
			}

			var scores = new (TerrarianGoal g, float s)[]
			{
				(TerrarianGoal.Flee, flee), (TerrarianGoal.Defend, fight), (TerrarianGoal.BuildHouse, build), (TerrarianGoal.GatherWood, gather), (TerrarianGoal.GatherStone, gatherStone),
				(TerrarianGoal.Farm, farm), (TerrarianGoal.Craft, craft), (TerrarianGoal.Socialize, social),
				(TerrarianGoal.Hobby, hobby), (TerrarianGoal.Explore, 0.2f),
			};
			var best = scores.OrderByDescending(x => x.s).First();
			Goal = best.s >= 0.2f ? best.g : TerrarianGoal.Idle;
			goalTimer = Goal == TerrarianGoal.Idle ? 180 : (Goal == TerrarianGoal.Defend || Goal == TerrarianGoal.Flee ? 60 : 900);
			hobbyTicks = 0;
		}

		// ============================== interaction ==============================
		void HandleTalking()
		{
			Player pl = Main.LocalPlayer;
			if (Math.Abs(pl.Center.X - Npc.Center.X) > 16f) { Npc.direction = pl.Center.X > Npc.Center.X ? 1 : -1; Npc.spriteDirection = Npc.direction; }
			Npc.velocity.X = 0f;                 // stands still and listens
			TicksSinceSocial = 0;

			if (UnderAttack > 0) { body.EndInteraction(); return; }
			if (body.PlayerAffinity < -0.35f) { Say("That's it, I'm leaving!"); body.EndInteraction(); Flee(pl.Center, 300); return; }
			if (++talkTicks > 900 + (int)(body.Sociability * 3600f)) // introverts run out of patience much sooner
			{
				Say("I need a little space.");
				body.EndInteraction();
				Flee(pl.Center, 120);
			}
		}

		/// <summary>Run away from a point for a while.</summary>
		public void Flee(Vector2 from, int ticks)
		{
			fleeFrom = from;
			fleeTicks = ticks;
			Goal = TerrarianGoal.Flee;
			goalTimer = 60;
		}

		public void OnHitByPlayer(Player p)
		{
			UnderAttack = 300;
			body.EndInteraction();
			Flee(p.Center, 300);
		}

		// ============================== light ==============================
		void UpdateLight()
		{
			int tx = (int)(Npc.Center.X / 16f), ty = (int)(Npc.Center.Y / 16f);
			needsLight = !Main.dayTime || ty > Main.worldSurface;           // night, or underground
			hasPortableLight = body.CountItem(ItemID.Torch) > 0 || body.CountItem(ItemID.MiningHelmet) > 0;
			lit = !needsLight || hasPortableLight || TorchNear(tx, ty, 8);
		}

		static bool TorchNear(int cx, int cy, int r)
		{
			for (int x = cx - r; x <= cx + r; x++)
				for (int y = cy - r; y <= cy + r; y++)
					if (WorldGen.InWorld(x, y, 5) && Main.tile[x, y].HasTile && TileID.Sets.Torch[Main.tile[x, y].TileType]) return true;
			return false;
		}

		/// <summary>Around the house, or deep underground, with nothing glowing nearby: stick a torch in the floor.</summary>
		void MaybePlaceTorch()
		{
			if (!needsLight || body.CountItem(ItemID.Torch) < 2 || Npc.velocity.Y != 0f) return;
			int tx = (int)(Npc.Center.X / 16f), fy = (int)(Npc.Bottom.Y / 16f);
			bool atHome = body.HasHome && Math.Abs(tx - HomeTile.X) < 14;
			if (!atHome && fy <= Main.worldSurface) return;
			if (TorchNear(tx, fy, 7)) return;

			int x = tx + Npc.direction * 2, y = fy - 1;
			if (!WorldGen.InWorld(x, y, 10) || Main.tile[x, y].HasTile || !HousePlanner.IsSolid(Main.tile[x, y + 1])) return;
			WorldGen.PlaceTile(x, y, TileID.Torches, true, false, -1, 0);
			if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Torches) body.TryConsume(ItemID.Torch, 1);
		}

		// ============================== perception ==============================
		/// <summary>The centre trunk tile of a tree: a Trees tile standing on non-tree ground with more trunk above it (root flares have none).</summary>
		public static bool IsTreeBase(int x, int y)
		{
			Tile t = Main.tile[x, y];
			if (!t.HasTile || t.TileType != TileID.Trees) return false;
			Tile above = Main.tile[x, y - 1], below = Main.tile[x, y + 1];
			return above.HasTile && above.TileType == TileID.Trees && below.HasTile && below.TileType != TileID.Trees;
		}

		static int TrunkHeight(Point b)
		{
			int h = 0;
			while (h < 40 && Main.tile[b.X, b.Y - h].HasTile && Main.tile[b.X, b.Y - h].TileType == TileID.Trees) h++;
			return h;
		}

		static bool IsExposed(int x, int y) =>
			!HousePlanner.IsSolid(Main.tile[x + 1, y]) || !HousePlanner.IsSolid(Main.tile[x - 1, y]) ||
			!HousePlanner.IsSolid(Main.tile[x, y + 1]) || !HousePlanner.IsSolid(Main.tile[x, y - 1]);

		bool CanSee(int tx, int ty) =>
			Collision.CanHitLine(Npc.position, Npc.width, Npc.height, new Vector2(tx * 16 + 8, ty * 16 + 8), 1, 1);

		void Perceive()
		{
			int sight = lit ? SightTiles : DarkSightTiles;   // can't see far in the dark without a light
			int cx = (int)(Npc.Center.X / 16f), cy = (int)(Npc.Center.Y / 16f);
			var counts = new Dictionary<Point, int[]>();
			int[] Slot(int x, int y)
			{
				Point r = RegionMemory.RegionOf(x, y);
				if (!counts.TryGetValue(r, out int[] a)) counts[r] = a = new int[3];
				return a;
			}
			Slot(cx, cy);

			for (int x = cx - sight; x <= cx + sight; x++)
			{
				for (int y = cy - sight / 2; y <= cy + sight / 2; y++)
				{
					if (!WorldGen.InWorld(x, y, 10)) continue;
					Tile t = Main.tile[x, y];

					if (t.LiquidAmount > 100 && t.LiquidType == LiquidID.Water)
					{
						Slot(x, y)[2]++;
						if (!t.HasTile && Main.tile[x, y - 1].LiquidAmount == 0 && (x + y) % 7 == 0) Memory.Water.Add(new Point(x, y));
					}
					if (!t.HasTile) continue;

					if (t.TileType == TileID.Trees) { if (IsTreeBase(x, y) && CanSee(x, y)) { Slot(x, y)[0]++; Memory.Trees.Add(new Point(x, y)); } }
					else if (TileID.Sets.Ore[t.TileType]) { if (IsExposed(x, y)) { Slot(x, y)[1]++; Memory.Ores.Add(new Point(x, y)); } }
					else if (t.TileType == TileID.Plants && (x + y) % 5 == 0) Memory.Herbs.Add(new Point(x, y));
					else if (t.TileType == TileID.Stone && (x + y) % 3 == 0 && IsExposed(x, y)) Memory.Stones.Add(new Point(x, y));
				}
			}

			foreach (var kv in counts)
				Memory.Regions.Observe(kv.Key, Math.Min(255, kv.Value[0] * 10), Math.Min(255, kv.Value[1] * 10), Math.Min(255, kv.Value[2] / 4));
		}

		Terrarian FindOtherTerrarian()
		{
			Terrarian best = null;
			float bestDist = (lit ? SightTiles : DarkSightTiles) * 16f;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active || n.whoAmI == Npc.whoAmI || n.ModNPC is not Terrarian other) continue;
				float d = Npc.Distance(n.Center);
				if (d < bestDist && Collision.CanHitLine(Npc.position, Npc.width, Npc.height, n.position, n.width, n.height)) { best = other; bestDist = d; }
			}
			return best;
		}

		NPC FindHostile(float range)
		{
			NPC best = null;
			float bestDist = lit ? range : Math.Min(range, DarkSightTiles * 16f);
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active || n.friendly || n.townNPC || n.damage <= 0 || n.lifeMax <= 5 || n.dontTakeDamage) continue;
				float d = Npc.Distance(n.Center);
				if (d < bestDist && Collision.CanHitLine(Npc.position, Npc.width, Npc.height, n.position, n.width, n.height)) { best = n; bestDist = d; }
			}
			return best;
		}

		bool ThreatPresent()
		{
			NPC foe = FindHostile(IsHunter ? 25 * 16f : 14 * 16f);
			if (foe == null) return false;
			float d = Npc.Distance(foe.Center);
			bool hurt = Npc.life < Npc.lifeMax * (body.Courage > 0.8f ? 0.15f : 0.3f);
			return hurt || UnderAttack > 0 || (IsHunter && Npc.life > Npc.lifeMax * 0.5f) || (IsAverse && d < 10 * 16f) || d < 4 * 16f;
		}

		static Point? Nearest(CappedPointList list, float fromX)
		{
			Point? best = null;
			float bd = float.MaxValue;
			foreach (Point p in list.Items)
			{
				float d = Math.Abs(p.X * 16f - fromX);
				if (d < bd) { bd = d; best = p; }
			}
			return best;
		}

		// ============================== movement ==============================
		void WalkTowards(float targetX, float speed = 1.5f)
		{
			float dx = targetX - Npc.Center.X;
			if (Math.Abs(dx) < 8f) { Npc.velocity.X *= 0.6f; return; }  // close enough: settle, don't twitch around the spot

			wantedMove = true;
			int dir = dx > 0 ? 1 : -1;
			if (Math.Abs(dx) > 14f || Npc.direction == 0) { Npc.direction = dir; Npc.spriteDirection = dir; } // hysteresis: no flip-flop while arriving
			float s = Math.Min(speed, 0.4f + Math.Abs(dx) * 0.04f);                                          // ease in, so we don't overshoot
			Npc.velocity.X = MathHelper.Lerp(Npc.velocity.X, dir * s, 0.2f);

			// Walk up 1-block steps and slopes exactly like the player does (vanilla only does this for its own fighter AI).
			Collision.StepUp(ref Npc.position, ref Npc.velocity, Npc.width, Npc.height, ref Npc.stepSpeed, ref Npc.gfxOffY);

			if (Npc.collideX && Npc.velocity.Y == 0f)
			{
				// Measure the obstacle ahead and jump exactly high enough (gravity 0.3 => rise = v^2 / 0.6). Walls over 4 tall: turn around.
				int fx = (int)((Npc.Center.X + dir * (Npc.width / 2f + 6f)) / 16f), fy = (int)((Npc.Bottom.Y - 1f) / 16f);
				int h = 0;
				while (h < 6 && HousePlanner.IsSolid(Main.tile[fx, fy - h])) h++;
				if (h >= 1 && h <= 4) Npc.velocity.Y = -(float)Math.Sqrt(0.6 * (h * 16 + 12));
				else if (h > 4 && turnCooldown == 0) { exploreDir = -exploreDir; turnCooldown = 90; }
			}
		}

		void Stop() => Npc.velocity.X *= 0.8f;

		/// <summary>Walk until the tile is within reach. Gives up after ~15 seconds so an unreachable target never freezes the Terrarian.</summary>
		bool Approach(Point tile, float reachPx, out bool giveUp)
		{
			giveUp = false;
			Vector2 w = new(tile.X * 16 + 8, tile.Y * 16 + 8);
			if (Npc.Distance(w) <= reachPx) { approachTicks = 0; return true; }

			if (approachTarget != tile) { approachTarget = tile; approachTicks = 0; }
			if (++approachTicks > 900) { giveUp = true; approachTarget = null; approachTicks = 0; return false; }
			if (approachTicks % 180 == 0) approachSide = -approachSide;

			if (Math.Abs(w.X - Npc.Center.X) < 16f) WalkTowards(Npc.Center.X + approachSide * 64f);
			else WalkTowards(w.X);
			return false;
		}

		bool BreakTile(Point t, int hitsNeeded)
		{
			if (breakTarget != t) { breakTarget = t; breakHits = 0; }
			if (actionCooldown > 0) return false;
			actionCooldown = Math.Max(8, 28 - body.Physical * 2);
			breakHits++;
			SoundEngine.PlaySound(SoundID.Dig, new Vector2(t.X * 16, t.Y * 16));
			if (breakHits < hitsNeeded) return false;
			WorldGen.KillTile(t.X, t.Y);
			breakTarget = null;
			return true;
		}

		void EnsureNotInsideBlocks()
		{
			if (!Collision.SolidCollision(Npc.position, Npc.width, Npc.height)) return;
			for (int i = 0; i < 30; i++)
			{
				Npc.position.Y -= 16f;
				if (!Collision.SolidCollision(Npc.position, Npc.width, Npc.height)) { Npc.velocity = Vector2.Zero; return; }
			}
		}

		void SampleStuck()
		{
			if (wantedMove)
			{
				bool moved = Math.Abs(Npc.Center.X - lastSampleX) > 6f || Math.Abs(Npc.Center.Y - lastSampleY) > 6f;
				stuckSamples = moved ? 0 : stuckSamples + 1;
			}
			else stuckSamples = 0;
			lastSampleX = Npc.Center.X; lastSampleY = Npc.Center.Y;
			if (stuckSamples >= 4) { stuckSamples = 0; escapeTicks = 360; escapeDir = Main.rand.NextBool() ? 1 : -1; }
		}

		/// <summary>Climb out of a pit: dig a 1:1 staircase to one side (each step is 1 higher), then walk up it.</summary>
		void DoEscape()
		{
			if (escapeTicks % 120 == 0) escapeDir = -escapeDir;
			int tx = (int)(Npc.Center.X / 16f), fy = (int)(Npc.Bottom.Y / 16f);

			if (actionCooldown == 0)
			{
				for (int k = 1; k <= 4; k++)
					for (int h = 1; h <= 3; h++)
					{
						int x = tx + escapeDir * k, y = fy - k - h;
						if (!WorldGen.InWorld(x, y, 10) || !HousePlanner.IsSolid(Main.tile[x, y]) || HousePlanner.NearLiquid(x, y)) continue;
						WorldGen.KillTile(x, y);
						actionCooldown = Math.Max(8, 24 - body.Physical * 2);
						Stop();
						return;
					}
			}
			WalkTowards(Npc.Center.X + escapeDir * 100f);
		}

		// ============================== basic goals ==============================
		bool DoIdle() { Stop(); return false; }

		bool DoExplore()
		{
			int tileX = (int)(Npc.Center.X / 16f);
			if (tileX < 100 || tileX > Main.maxTilesX - 100) exploreDir = tileX < 100 ? 1 : -1;
			if (++exploreTicks % 600 == 0) exploreDir = -exploreDir;
			WalkTowards(Npc.Center.X + exploreDir * 200f);
			return false;
		}

		bool DoSocialize()
		{
			Terrarian other = FindOtherTerrarian();
			if (other == null) return true;
			if (Npc.Distance(other.NPC.Center) > 48f) { WalkTowards(other.NPC.Center.X); return false; }

			Stop();
			if (actionCooldown > 0) return false;
			actionCooldown = 120;

			TicksSinceSocial = 0;
			other.Mind.TicksSinceSocial = 0;
			float gain = 0.1f + body.Social * 0.01f;
			Memory.Affinity[other.Id] = Math.Min(1f, Memory.Affinity.GetValueOrDefault(other.Id) + gain);
			other.Mind.Memory.Affinity[body.Id] = Math.Min(1f, other.Mind.Memory.Affinity.GetValueOrDefault(body.Id) + gain);

			bool traded = (!body.HasHome && TerrarianEconomy.TryTrade(body, other)) || (!other.HasHome && TerrarianEconomy.TryTrade(other, body));
			Say(traded ? "Pleasure doing business!" : "Hello there!");
			return true;
		}

		// ============================== combat ==============================
		bool DoFlee()
		{
			if (fleeTicks <= 0) return true;
			fleeTicks--;
			float away = Npc.Center.X >= fleeFrom.X ? 1f : -1f;
			float target = Npc.Center.X + away * 400f;
			if (body.HasHome && Math.Sign(body.HomePosition.X - Npc.Center.X) == (int)away) target = body.HomePosition.X; // run home if that's away from the threat
			WalkTowards(target, 2.6f);
			return false;
		}

		/// <summary>
		/// Uses the preferred weapon: sword up close, bow with arrows from the inventory, wand bolts for casters.
		/// With no usable weapon the Terrarian punches: damage and knockback scale with Physical.
		/// </summary>
		bool DoFight()
		{
			NPC foe = FindHostile(IsHunter ? 25 * 16f : 14 * 16f);
			if (foe == null) return true;

			Item weapon = body.PreferredWeapon();
			AttackKind kind = weapon == null ? AttackKind.Fists
				: weapon.useAmmo == AmmoID.Arrow ? AttackKind.Arrow
				: weapon.CountsAsClass(DamageClass.Melee) ? AttackKind.Melee : AttackKind.Bolt;

			float range = kind switch { AttackKind.Fists => 30f, AttackKind.Melee => 54f, _ => 260f };
			if (Npc.Distance(foe.Center) > range) { WalkTowards(foe.Center.X, 2f); return false; }

			Stop();
			int dir = foe.Center.X > Npc.Center.X ? 1 : -1;
			if (Math.Abs(foe.Center.X - Npc.Center.X) > 10f) { Npc.direction = dir; Npc.spriteDirection = dir; }
			if (actionCooldown > 0) return false;

			Vector2 aim = (foe.Center - Npc.Center).SafeNormalize(Vector2.UnitX * dir);
			switch (kind)
			{
				case AttackKind.Fists:
				{
					int dmg = 2 + body.Physical / 2;
					float kb = 2f + body.Physical * 0.6f;
					foe.SimpleStrikeNPC(dmg, dir, false, kb);
					SoundEngine.PlaySound(SoundID.Item1, Npc.Center);
					actionCooldown = 40;
					break;
				}
				case AttackKind.Melee:
				{
					int dmg = weapon.damage + body.Physical / 2;
					foe.SimpleStrikeNPC(dmg, dir, false, weapon.knockBack);
					SoundEngine.PlaySound(SoundID.Item1, Npc.Center);
					for (int i = 0; i < 5; i++) Dust.NewDust(foe.position, foe.width, foe.height, DustID.Blood);
					actionCooldown = Math.Max(15, weapon.useTime);
					break;
				}
				case AttackKind.Arrow:
				{
					Item ammo = body.FindAmmo(AmmoID.Arrow);
					if (ammo == null) { actionCooldown = 20; break; }
					Projectile.NewProjectile(Npc.GetSource_FromAI(), Npc.Center, aim * 14f, ammo.shoot, weapon.damage + ammo.damage, weapon.knockBack, Main.myPlayer);
					body.TryConsume(ammo.type, 1);
					SoundEngine.PlaySound(SoundID.Item5, Npc.Center);
					actionCooldown = weapon.useTime + 10;
					break;
				}
				default: // magic / summoner: the weapon's own projectile (Apprentice Wand -> TerrarianBolt)
				{
					float speed = weapon.shootSpeed > 0f ? weapon.shootSpeed : 10f;
					if (weapon.shoot > 0)
						Projectile.NewProjectile(Npc.GetSource_FromAI(), Npc.Center, aim * speed, weapon.shoot, weapon.damage + body.Intelligence, weapon.knockBack, Main.myPlayer);
					SoundEngine.PlaySound(SoundID.Item8, Npc.Center);
					actionCooldown = Math.Max(20, weapon.useTime);
					break;
				}
			}
			return false;
		}

		// ============================== wood: chopping, replanting, farming ==============================
		ChopResult Chop(Point p)
		{
			if (!IsTreeBase(p.X, p.Y)) { if (chopTarget == p) chopTarget = null; return ChopResult.Invalid; }
			if (!Approach(p, ChopReachPx, out bool giveUp)) return giveUp ? ChopResult.Invalid : ChopResult.Working;

			Stop();
			Npc.direction = p.X * 16 + 8 > Npc.Center.X ? 1 : -1;
			Npc.spriteDirection = Npc.direction;

			if (chopTarget != p) { chopTarget = p; chopProgress = 0f; chopNeeded = 60f + 25f * TrunkHeight(p); swingTimer = 20; }
			if (--swingTimer <= 0)
			{
				int axe = body.AxePower;
				swingTimer = Math.Max(18, 50 - body.Physical * 2 - axe);
				chopProgress += 18f + body.Physical * 4f + axe * 3f;
				SoundEngine.PlaySound(SoundID.Item1, Npc.Center);
				Dust.NewDust(new Vector2(p.X * 16, p.Y * 16), 16, 16, DustID.WoodFurniture);
			}
			if (chopProgress < chopNeeded) return ChopResult.Working;

			WorldGen.KillTile(p.X, p.Y);
			chopTarget = null;
			return ChopResult.Done;
		}

		void ScheduleReplant(Point p)
		{
			if (body.CountItem(ItemID.Acorn) <= 0) return;
			bool farmer = body.Profession == Profession.WoodFarmer;
			if (!farmer)
			{
				if (body.Stewardship < 0.3f) return;
				if (Main.rand.NextFloat() > body.Stewardship) return;
			}
			replants.Add((p, Main.GameUpdateCount + 180));
		}

		void ProcessReplants()
		{
			for (int i = replants.Count - 1; i >= 0; i--)
			{
				var (p, due) = replants[i];
				if (Main.GameUpdateCount < due) continue;
				replants.RemoveAt(i);
				if (Npc.Distance(new Vector2(p.X * 16, p.Y * 16)) > ReachPx * 2f) continue;
				if (TryPlantSapling(p.X, p.Y)) { body.TryConsume(ItemID.Acorn, 1); Say("Grow well!"); }
			}
		}

		static bool TryPlantSapling(int x, int y)
		{
			if (!WorldGen.InWorld(x, y, 10) || Main.tile[x, y].HasTile) return false;
			Tile below = Main.tile[x, y + 1];
			if (!below.HasTile || below.TileType != TileID.Grass) return false;
			WorldGen.PlaceTile(x, y, TileID.Saplings, true, false, -1, 0);
			return Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Saplings;
		}

		bool DoGatherWood()
		{
			if (body.CountItem(ItemID.Wood) >= GatherWoodTarget) return true;

			Point? target = chopTarget ?? Nearest(Memory.Trees, Npc.Center.X);
			if (target == null)
			{
				if (Memory.Regions.TryBest(ResourceKind.Forest, Npc.Center, out Point region))
				{
					Vector2 c = RegionMemory.CenterOf(region);
					if (Math.Abs(c.X - Npc.Center.X) > 16 * 15) { WalkTowards(c.X); return false; }
					Memory.Regions.Weaken(region, ResourceKind.Forest);
					return false;
				}
				return DoExplore();
			}

			Point p = target.Value;
			switch (Chop(p))
			{
				case ChopResult.Done: Memory.Trees.Remove(p); ScheduleReplant(p); break;
				case ChopResult.Invalid: Memory.Trees.Remove(p); break;
			}
			return false;
		}

		bool DoFarm()
		{
			Point farm = body.FarmCenter ?? (body.HasHome
				? new Point((int)(body.HomePosition.X / 16f), (int)(body.HomePosition.Y / 16f))
				: new Point((int)(Npc.Center.X / 16f), (int)(Npc.Center.Y / 16f)));
			body.FarmCenter = farm;

			Memory.FarmSaplings.RemoveAll(p => { Tile t = Main.tile[p.X, p.Y]; return !(t.HasTile && (t.TileType == TileID.Saplings || t.TileType == TileID.Trees)); });

			if (body.CountItem(ItemID.Wood) < FarmWoodCeiling)
			{
				Point? mature = chopTarget;
				if (mature == null)
					foreach (Point p in Memory.FarmSaplings.Items) if (IsTreeBase(p.X, p.Y)) { mature = p; break; }
				if (mature != null)
				{
					Point p = mature.Value;
					switch (Chop(p))
					{
						case ChopResult.Done: Memory.FarmSaplings.Remove(p); ScheduleReplant(p); break;
						case ChopResult.Invalid: Memory.FarmSaplings.Remove(p); break;
					}
					return false;
				}
			}

			int target = body.Profession == Profession.WoodFarmer ? 8 : 3;
			if (Memory.FarmSaplings.Count < target && body.CountItem(ItemID.Acorn) > 0)
			{
				for (int i = 0; i < target * 2; i++)
				{
					int x = farm.X + (i % 2 == 0 ? i / 2 : -(i / 2 + 1)) * 5;
					if (Memory.FarmSaplings.Items.Any(s => Math.Abs(s.X - x) < 4)) continue;
					int s = HousePlanner.FindSurface(x, farm.Y);
					if (s < 0 || Main.tile[x, s].TileType != TileID.Grass) continue;

					Point spot = new(x, s - 1);
					if (!Approach(spot, ReachPx, out _)) return false;
					Stop();
					if (actionCooldown == 0)
					{
						if (TryPlantSapling(spot.X, spot.Y)) { body.TryConsume(ItemID.Acorn, 1); Memory.FarmSaplings.Add(spot); }
						actionCooldown = 60;
					}
					return false;
				}
			}

			WalkTowards(farm.X * 16f + (float)Math.Sin(Main.GameUpdateCount / 200f) * 160f, 0.8f);
			return ++hobbyTicks > 600;
		}

		/// <summary>Collects stone for the nicer brick tier of house. Gives up (and settles for wood) if none is ever found.</summary>
		bool DoGatherStone()
		{
			if (body.CountItem(ItemID.StoneBlock) >= 100) return true;

			Point? stone = breakTarget ?? Nearest(Memory.Stones, Npc.Center.X);
			if (stone == null)
			{
				if (++stoneSearchTicks > 4000) { body.HouseTier = 0; stoneSearchTicks = 0; return true; }
				return DoExplore();
			}
			Point p = stone.Value;
			if (!Main.tile[p.X, p.Y].HasTile || HousePlanner.NearLiquid(p.X, p.Y)) { Memory.Stones.Remove(p); breakTarget = null; return false; }
			if (!Approach(p, ReachPx, out bool giveUp)) { if (giveUp) Memory.Stones.Remove(p); return false; }
			Stop();
			if (BreakTile(p, 3)) Memory.Stones.Remove(p);
			return false;
		}

		// ============================== hobbies (by lifestyle) ==============================
		bool DoHobby()
		{
			if (body.Lifestyle == Lifestyle.Gardener) return DoFarm();
			if (++hobbyTicks >= 900) { TicksSinceHobby = 0; return true; }

			switch (body.Lifestyle)
			{
				case Lifestyle.Miner: return HobbyMine();
				case Lifestyle.Angler: return HobbyFish();
				case Lifestyle.Herbalist: return HobbyForage();
				case Lifestyle.Explorer: return DoExplore();
				default: // fighters patrol a wide area looking for trouble; builders/merchants potter near home
					float centre = body.HasHome ? body.HomePosition.X : Npc.Center.X;
					float amp = IsCombatant ? 420f : 160f;
					WalkTowards(centre + (float)Math.Sin(Main.GameUpdateCount / 120f) * amp, IsCombatant ? 1.1f : 0.8f);
					return false;
			}
		}

		bool GoToRemembered(ResourceKind kind)
		{
			if (Memory.Regions.TryBest(kind, Npc.Center, out Point r)) { WalkTowards(RegionMemory.CenterOf(r).X); return true; }
			DoExplore();
			return false;
		}

		bool HobbyMine()
		{
			Point? ore = breakTarget ?? Nearest(Memory.Ores, Npc.Center.X);
			if (ore == null) { GoToRemembered(ResourceKind.Ore); return false; }
			Point p = ore.Value;
			if (!Main.tile[p.X, p.Y].HasTile || HousePlanner.NearLiquid(p.X, p.Y)) { Memory.Ores.Remove(p); breakTarget = null; return false; } // never open a wall to water
			if (!Approach(p, ReachPx, out bool giveUp)) { if (giveUp) Memory.Ores.Remove(p); return false; }
			Stop();
			if (BreakTile(p, 4)) Memory.Ores.Remove(p);
			return false;
		}

		bool HobbyFish()
		{
			Point? water = Nearest(Memory.Water, Npc.Center.X);
			if (water == null) { GoToRemembered(ResourceKind.Water); return false; }
			float wx = water.Value.X * 16 + 8;
			if (Math.Abs(wx - Npc.Center.X) > 48f) { WalkTowards(wx); return false; }
			Stop();
			Npc.direction = wx > Npc.Center.X ? 1 : -1;
			if (++fishTimer > 300)
			{
				fishTimer = 0;
				if (Main.rand.NextBool(2)) { body.AddItem(Terrarian.MakeItem(Main.rand.NextBool() ? ItemID.Bass : ItemID.Trout, 1)); Say("Got one!"); }
			}
			return false;
		}

		bool HobbyForage()
		{
			Point? herb = Nearest(Memory.Herbs, Npc.Center.X);
			if (herb == null) return DoExplore();
			Point p = herb.Value;
			if (!Main.tile[p.X, p.Y].HasTile || Main.tile[p.X, p.Y].TileType != TileID.Plants) { Memory.Herbs.Remove(p); return false; }
			if (!Approach(p, ReachPx, out bool giveUp)) { if (giveUp) Memory.Herbs.Remove(p); return false; }
			Stop();
			if (BreakTile(p, 1))
			{
				Memory.Herbs.Remove(p);
				if (Main.rand.NextBool(4)) body.AddItem(Terrarian.MakeItem(Main.rand.NextBool() ? ItemID.Mushroom : ItemID.Daybloom, 1));
			}
			return false;
		}

		// ============================== crafting ==============================
		bool BenchNear(Point centre, int radius)
		{
			for (int x = centre.X - radius; x <= centre.X + radius; x++)
				for (int y = centre.Y - radius; y <= centre.Y + radius; y++)
					if (WorldGen.InWorld(x, y, 5) && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.WorkBenches) return true;
			return false;
		}

		Point HomeTile => new((int)(body.HomePosition.X / 16f), (int)(body.HomePosition.Y / 16f));

		int CraftWant()
		{
			if (!body.HasHome) return 0;
			if (!BenchNear(HomeTile, 12))
				return body.CountItem(ItemID.WorkBench) > 0 || body.CountItem(ItemID.Wood) >= 10 ? ItemID.WorkBench : 0;

			int item = body.Lifestyle switch { Lifestyle.Melee => ItemID.WoodenSword, Lifestyle.Ranger => ItemID.WoodenBow, _ => 0 };
			return item != 0 && body.CountItem(item) < 2 && body.CountItem(ItemID.Wood) >= 20 ? item : 0;
		}

		bool DoCraft()
		{
			int want = CraftWant();
			if (want == 0) { TicksSinceCraft = 0; return true; }
			Point home = HomeTile;

			if (want == ItemID.WorkBench && body.CountItem(ItemID.WorkBench) > 0)
			{
				int floorRow = home.Y + 2;
				int i = benchTries % 14, x = home.X + (i % 2 == 0 ? 1 : -1) * (3 + i / 2);
				Point spot = new(x, floorRow - 1);
				if (!Approach(spot, ReachPx, out bool giveUp)) { if (giveUp) benchTries++; return false; }
				Stop();
				if (actionCooldown > 0) return false;
				actionCooldown = 30;
				WorldGen.PlaceObject(spot.X, spot.Y, TileID.WorkBenches, true, 0);
				if (Main.tile[spot.X, spot.Y].HasTile && Main.tile[spot.X, spot.Y].TileType == TileID.WorkBenches) { body.TryConsume(ItemID.WorkBench, 1); Say("A proper workbench!"); }
				else benchTries++;
				return false;
			}

			Recipe r = TerrarianCrafting.Find(want);
			if (r == null || !TerrarianCrafting.HasIngredients(body, r)) { TicksSinceCraft = 0; return true; }

			if (TerrarianCrafting.NeedsBench(r) && !BenchNear(new Point((int)(Npc.Center.X / 16f), (int)(Npc.Center.Y / 16f)), 4))
			{ WalkTowards(home.X * 16f); return false; }

			Stop();
			if (++craftTimer < 120) return false;
			craftTimer = 0;
			TerrarianCrafting.Craft(body, r);
			TicksSinceCraft = 0;
			Say("Made something!");
			return true;
		}

		// ============================== building ==============================
		bool DoBuildHouse()
		{
			if (Memory.Plan == null)
			{
				if (planRetry > 0) { planRetry--; return DoExplore(); }
				HousePlan plan = HousePlanner.TryPlan(EffectiveStyle(), (int)(Npc.Center.X / 16f), (int)(Npc.Bottom.Y / 16f), body.HouseTier,
					area => HomeRegistry.IsFree(body.Id, area));
				if (plan == null) { planFailures++; planRetry = 200; return DoExplore(); } // no luck here: look elsewhere, then lower standards
				HomeRegistry.Claim(body.Id, plan.Bounds);                                    // nobody else may build here now
				Memory.Plan = plan;
				return false;
			}

			HousePlan p = Memory.Plan;
			if (p.Queue.Count == 0)
			{
				body.SetHome(p.Home);
				body.HomeBounds = p.Bounds;
				if (body.Profession == Profession.WoodFarmer && body.FarmCenter == null)
					body.FarmCenter = new Point((int)(p.Home.X / 16f), (int)(p.Home.Y / 16f));
				Memory.Plan = null;
				planFailures = 0;
				Say("Home sweet home!");
				return true;
			}

			BlueprintTile next = p.Queue.Peek();
			int x = p.X + next.RelativeX, y = p.Y + next.RelativeY;
			Point site = new(x, y);
			if (!WorldGen.InWorld(x, y, 10)) { p.Queue.Dequeue(); return false; }

			if (next.TileID == HousePlanner.ChopTree)
			{
				if (Chop(site) != ChopResult.Working) p.Queue.Dequeue();
				return false;
			}

			if (!Approach(site, ReachPx, out bool giveUp)) { if (giveUp) p.Queue.Dequeue(); return false; }
			Stop();
			if (actionCooldown > 0) return false;

			Tile tile = Main.tile[x, y];
			if (next.TileID >= HousePlanner.WallBase && next.TileID < HousePlanner.ChopTree) // background wall
			{
				p.Queue.Dequeue();
				if (tile.WallType == 0) { WorldGen.PlaceWall(x, y, next.TileID - HousePlanner.WallBase, true); actionCooldown = 2; }
				return false;
			}
			if (next.TileID == HousePlanner.Dig)
			{
				if (HousePlanner.NearLiquid(x, y)) { p.Queue.Dequeue(); return false; } // never open a wall to water
				if (!tile.HasTile) { p.Queue.Dequeue(); return false; }
				if (BreakTile(site, 1)) p.Queue.Dequeue();
				return false;
			}

			if (tile.HasTile)
			{
				if (HousePlanner.IsSolid(tile)) { p.Queue.Dequeue(); return false; }
				WorldGen.KillTile(x, y, false, false, true);
				actionCooldown = 6;
				return false;
			}

			bool furniture = HousePlanner.Furniture.Contains(next.TileID);
			bool supported = HousePlanner.IsSolid(Main.tile[x, y + 1]) ||
				(!furniture && (HousePlanner.IsSolid(Main.tile[x - 1, y]) || HousePlanner.IsSolid(Main.tile[x + 1, y]) || HousePlanner.IsSolid(Main.tile[x, y - 1]))) ||
				next.TileID == TileID.Torches;
			if (!supported)
			{
				if (deferStreak++ > p.Queue.Count + 2) { p.Queue.Dequeue(); deferStreak = 0; }
				else p.Queue.Enqueue(p.Queue.Dequeue());
				return false;
			}
			deferStreak = 0;

			int material = MaterialFor(next.TileID);
			if (material > 0 && !body.TryConsume(material, 1) && next.TileID != TileID.Dirt) return true;

			p.Queue.Dequeue();
			actionCooldown = 6;
			if (furniture) WorldGen.PlaceObject(x, y, next.TileID, true, 0, 0, -1, Npc.direction);
			else WorldGen.PlaceTile(x, y, next.TileID, true, true, -1, 0);
			return false;
		}

		static int MaterialFor(ushort tile) => tile switch
		{
			TileID.WoodBlock or TileID.Platforms => ItemID.Wood,
			TileID.Stone => ItemID.StoneBlock,
			TileID.Dirt => ItemID.DirtBlock,
			TileID.GrayBrick => ItemID.StoneBlock,   // masonry is abstracted: 1 stone block -> 1 brick placed
			_ => -1,
		};

		// ============================== item pickup ==============================
		void PickUpNearbyItems()
		{
			for (int i = 0; i < Main.maxItems; i++)
			{
				Item it = Main.item[i];
				if (!it.active || it.IsAir || it.stack <= 0) continue;
				if (Npc.Distance(it.Center) > 48f || !Npc.Hitbox.Intersects(it.Hitbox)) continue;

				long coin = TerrarianEconomy.CoinValue(it.type);
				if (coin > 0)
				{
					body.Money += coin * it.stack;
					SoundEngine.PlaySound(SoundID.CoinPickup, Npc.position);
					it.TurnToAir(); it.active = false;
					break;
				}

				int before = it.stack;
				bool all = body.AddItem(it);
				if (all || it.stack != before)
				{
					SoundEngine.PlaySound(SoundID.Grab, Npc.position);
					if (all) { it.TurnToAir(); it.active = false; }
					break;
				}
			}
		}

		// ============================== persistence ==============================
		/// <summary>Everything a Terrarian needs so a reload doesn't wipe their life: area memory, relationships, farm, and the half-built house.</summary>
		public void Save(TagCompound tag)
		{
			tag["regions"] = Memory.Regions.Save();
			tag["planFailures"] = planFailures;
			tag["tsSocial"] = TicksSinceSocial;
			tag["tsHobby"] = TicksSinceHobby;
			tag["affKeys"] = Memory.Affinity.Keys.Select(k => k.ToString()).ToList();
			tag["affVals"] = Memory.Affinity.Values.ToList();

			var farm = new List<int>();
			foreach (Point p in Memory.FarmSaplings.Items) { farm.Add(p.X); farm.Add(p.Y); }
			tag["farmSap"] = farm;

			HousePlan plan = Memory.Plan;
			tag["hasPlan"] = plan != null;
			if (plan == null) return;
			var q = new List<int>(plan.Queue.Count * 3);
			foreach (BlueprintTile t in plan.Queue) { q.Add(t.RelativeX); q.Add(t.RelativeY); q.Add(t.TileID); }
			tag["planQ"] = q;
			tag["planX"] = plan.X; tag["planY"] = plan.Y;
			tag["planStyle"] = (int)plan.Style;
			tag["planHomeX"] = plan.Home.X; tag["planHomeY"] = plan.Home.Y;
			tag["planWood"] = plan.NeedsWood;
			tag["planBounds"] = new List<int> { plan.Bounds.X, plan.Bounds.Y, plan.Bounds.Width, plan.Bounds.Height };
		}

		public void Load(TagCompound tag)
		{
			Memory.Regions.Load(tag.GetIntArray("regions"));
			planFailures = tag.GetInt("planFailures");
			if (tag.ContainsKey("tsSocial")) { TicksSinceSocial = tag.GetInt("tsSocial"); TicksSinceHobby = tag.GetInt("tsHobby"); }

			Memory.Affinity.Clear();
			var keys = tag.GetList<string>("affKeys"); var vals = tag.GetList<float>("affVals");
			for (int i = 0; i < keys.Count && i < vals.Count; i++)
				if (Guid.TryParse(keys[i], out Guid g)) Memory.Affinity[g] = vals[i];

			var farm = tag.GetList<int>("farmSap");
			for (int i = 0; i + 1 < farm.Count; i += 2) Memory.FarmSaplings.Add(new Point(farm[i], farm[i + 1]));

			if (!tag.GetBool("hasPlan")) { Memory.Plan = null; return; }
			var q = tag.GetList<int>("planQ");
			var queue = new Queue<BlueprintTile>();
			for (int i = 0; i + 2 < q.Count; i += 3) queue.Enqueue(new BlueprintTile(q[i], q[i + 1], (ushort)q[i + 2]));
			Memory.Plan = new HousePlan
			{
				Queue = queue,
				X = tag.GetInt("planX"), Y = tag.GetInt("planY"),
				Style = (HouseStyle)tag.GetInt("planStyle"),
				Home = new Vector2(tag.GetFloat("planHomeX"), tag.GetFloat("planHomeY")),
				NeedsWood = tag.GetBool("planWood"),
			};
			var bb = tag.GetList<int>("planBounds");
			if (bb.Count == 4) { Memory.Plan.Bounds = new Rectangle(bb[0], bb[1], bb[2], bb[3]); HomeRegistry.Claim(body.Id, Memory.Plan.Bounds); }
		}
	}
}
