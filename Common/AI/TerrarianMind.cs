using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terrarians.Content.NPCs;
using Terrarians.Helper;

namespace Terrarians.Common.AI
{
	/// <summary>Single-player utility AI: perceive (limited sight) -> score goals -> run the best one.</summary>
	public class TerrarianMind
	{
		const int SightTiles = 25;
		const int BuildWoodThreshold = 50, GatherWoodTarget = 80, FarmWoodCeiling = 300;

		readonly Terrarian body;
		NPC Npc => body.NPC;

		public TerrarianMemory Memory = new();
		public TerrarianGoal Goal = TerrarianGoal.Idle;
		public int TicksSinceSocial = 1800, TicksSinceHobby;

		int goalTimer, actionCooldown, stuck, exploreDir = 1, exploreTicks, hobbyTicks, planRetry, planFailures, fishTimer;
		readonly List<(Point spot, uint due)> replants = new();

		public TerrarianMind(Terrarian body) { this.body = body; }

		// ============================== main loop ==============================
		public void Update()
		{
			TicksSinceSocial++;
			TicksSinceHobby++;
			if (actionCooldown > 0) actionCooldown--;

			if (Main.GameUpdateCount % 20 == 0) Perceive();
			if (Main.GameUpdateCount % 10 == 0) PickUpNearbyItems();
			if (Main.GameUpdateCount % 3600 == 0) Memory.Regions.Fade();
			ProcessReplants();

			if (--goalTimer <= 0) ChooseGoal();

			bool done = Goal switch
			{
				TerrarianGoal.GatherWood => DoGatherWood(),
				TerrarianGoal.BuildHouse => DoBuildHouse(),
				TerrarianGoal.Socialize => DoSocialize(),
				TerrarianGoal.Hobby => DoHobby(),
				TerrarianGoal.Farm => DoFarm(),
				TerrarianGoal.Defend => DoDefend(),
				TerrarianGoal.Explore => DoExplore(),
				_ => DoIdle(),
			};
			if (done) goalTimer = 0;
		}

		HouseStyle EffectiveStyle()
		{
			if (planFailures >= 6) return HouseStyle.Underground;               // really can't find anything: dig in
			if (planFailures >= 3 && body.HouseStyle == HouseStyle.Surface) return HouseStyle.Hillside; // no flat plot: make do
			return body.HouseStyle;
		}

		void ChooseGoal()
		{
			int wood = body.CountItem(ItemID.Wood), acorns = body.CountItem(ItemID.Acorn);
			float build = 0f, gather = 0f, farm = 0f;

			if (!body.HasHome)
			{
				bool needWood = EffectiveStyle() == HouseStyle.Surface;
				if (Memory.Plan != null) { if (!Memory.Plan.NeedsWood || wood > 0) build = 1f; else gather = 1f; }
				else if (!needWood || wood >= BuildWoodThreshold) build = 1f;
				else gather = 0.9f;
			}

			bool farmer = body.Profession == Profession.WoodFarmer;
			bool canFarm = acorns > 0 || Memory.FarmSaplings.Count > 0;
			if (farmer) { if (canFarm) farm = 0.8f; else gather = Math.Max(gather, 0.7f); } // no acorns: wild trees drop them
			else if (body.Lifestyle == Lifestyle.Gardener && canFarm) farm = 0.35f;

			float social = FindOtherTerrarian() != null ? Math.Min(1f, TicksSinceSocial / 1800f) * (0.4f + body.Social / 20f) : 0f;
			if (body.Lifestyle == Lifestyle.Merchant) social *= 1.5f;
			float hobby = Math.Min(1f, TicksSinceHobby / 5400f) * 0.6f;
			float defend = LifestyleInfo.IsCombat(body.Lifestyle) && FindHostile() != null ? 1.2f : 0f;

			var scores = new (TerrarianGoal g, float s)[]
			{
				(TerrarianGoal.Defend, defend), (TerrarianGoal.BuildHouse, build), (TerrarianGoal.GatherWood, gather),
				(TerrarianGoal.Farm, farm), (TerrarianGoal.Socialize, social), (TerrarianGoal.Hobby, hobby), (TerrarianGoal.Explore, 0.2f),
			};
			var best = scores.OrderByDescending(x => x.s).First();
			Goal = best.s >= 0.2f ? best.g : TerrarianGoal.Idle;
			goalTimer = Goal == TerrarianGoal.Idle ? 180 : (Goal == TerrarianGoal.Defend ? 60 : 900);
			hobbyTicks = 0;
		}

		// ============================== perception ==============================
		public static bool IsTreeBase(int x, int y)
		{
			Tile t = Main.tile[x, y];
			if (!t.HasTile || t.TileType != TileID.Trees) return false;
			Tile below = Main.tile[x, y + 1];
			return below.HasTile && below.TileType != TileID.Trees;
		}

		static bool IsExposed(int x, int y) =>
			!HousePlanner.IsSolid(Main.tile[x + 1, y]) || !HousePlanner.IsSolid(Main.tile[x - 1, y]) ||
			!HousePlanner.IsSolid(Main.tile[x, y + 1]) || !HousePlanner.IsSolid(Main.tile[x, y - 1]);

		bool CanSee(int tx, int ty) =>
			Collision.CanHitLine(Npc.position, Npc.width, Npc.height, new Vector2(tx * 16 + 8, ty * 16 + 8), 1, 1);

		void Perceive()
		{
			int cx = (int)(Npc.Center.X / 16f), cy = (int)(Npc.Center.Y / 16f);
			var counts = new Dictionary<Point, int[]>();
			int[] Slot(int x, int y)
			{
				Point r = RegionMemory.RegionOf(x, y);
				if (!counts.TryGetValue(r, out int[] a)) counts[r] = a = new int[3];
				return a;
			}
			Slot(cx, cy); // always learn about the region we're standing in, even if it's empty

			for (int x = cx - SightTiles; x <= cx + SightTiles; x++)
			{
				for (int y = cy - SightTiles / 2; y <= cy + SightTiles / 2; y++)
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
				}
			}

			foreach (var kv in counts)
				Memory.Regions.Observe(kv.Key, Math.Min(255, kv.Value[0] * 10), Math.Min(255, kv.Value[1] * 10), Math.Min(255, kv.Value[2] / 4));
		}

		Terrarian FindOtherTerrarian()
		{
			Terrarian best = null;
			float bestDist = SightTiles * 16f;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active || n.whoAmI == Npc.whoAmI || n.ModNPC is not Terrarian other) continue;
				float d = Npc.Distance(n.Center);
				if (d < bestDist && Collision.CanHitLine(Npc.position, Npc.width, Npc.height, n.position, n.width, n.height)) { best = other; bestDist = d; }
			}
			return best;
		}

		NPC FindHostile()
		{
			NPC best = null;
			float bestDist = 20 * 16f;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active || n.friendly || n.townNPC || n.damage <= 0 || n.lifeMax <= 5 || n.dontTakeDamage) continue;
				float d = Npc.Distance(n.Center);
				if (d < bestDist && Collision.CanHitLine(Npc.position, Npc.width, Npc.height, n.position, n.width, n.height)) { best = n; bestDist = d; }
			}
			return best;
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
			if (Math.Abs(dx) < 4f) { Npc.velocity.X *= 0.8f; return; }

			int dir = dx > 0 ? 1 : -1;
			Npc.direction = dir;
			Npc.spriteDirection = dir;
			Npc.velocity.X = MathHelper.Lerp(Npc.velocity.X, dir * speed, 0.15f);

			if (Npc.collideX)
			{
				if (Npc.velocity.Y == 0f) Npc.velocity.Y = -5.5f; // hop 1-3 tile ledges / stair steps
				if (++stuck > 90) { exploreDir = -exploreDir; stuck = 0; }
			}
			else stuck = 0;
		}

		void Stop() => Npc.velocity.X *= 0.8f;

		void Say(string text) => CombatText.NewText(Npc.getRect(), Color.LightGoldenrodYellow, text);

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

		bool DoDefend()
		{
			NPC foe = FindHostile();
			if (foe == null) return true;

			float range = body.Lifestyle switch { Lifestyle.Melee => 40f, Lifestyle.Ranger => 220f, Lifestyle.Magic => 260f, _ => 280f };
			if (Npc.Distance(foe.Center) > range) { WalkTowards(foe.Center.X, 2f); return false; }

			Stop();
			Npc.direction = foe.Center.X > Npc.Center.X ? 1 : -1;
			if (actionCooldown > 0) return false;

			int dmg = 5 + body.Physical * 2 + (body.Lifestyle == Lifestyle.Magic ? body.Intelligence * 2 : 0);
			foe.SimpleStrikeNPC(dmg, Npc.direction, false, 3f); // placeholder for real weapon/projectile pairs later
			int dust = body.Lifestyle switch { Lifestyle.Melee => DustID.Blood, Lifestyle.Ranger => DustID.Smoke, Lifestyle.Magic => DustID.MagicMirror, _ => DustID.PurpleTorch };
			for (int i = 0; i < 6; i++) Dust.NewDust(foe.position, foe.width, foe.height, dust);
			actionCooldown = body.Lifestyle == Lifestyle.Melee ? 30 : 45;
			return false;
		}

		// ============================== wood: gathering, replanting, farming ==============================
		/// <summary>Walks to a tree and fells it. Returns true on the tick the tree is felled.</summary>
		bool WalkAndChop(Point p)
		{
			if (!IsTreeBase(p.X, p.Y)) { Memory.Trees.Remove(p); return false; }
			float worldX = p.X * 16 + 8;
			if (Math.Abs(worldX - Npc.Center.X) > 40f) { WalkTowards(worldX); return false; }

			Stop();
			if (actionCooldown > 0) return false;
			WorldGen.KillTile(p.X, p.Y); // verify in testing: should fell the whole tree and drop wood (+ sometimes acorns)
			Memory.Trees.Remove(p);
			actionCooldown = 45;
			return true;
		}

		/// <summary>Lazy Terrarians (Stewardship &lt; 0.3) never replant; others replant with probability = Stewardship; farmers always do.</summary>
		void ScheduleReplant(Point p)
		{
			if (body.CountItem(ItemID.Acorn) <= 0) return;
			bool farmer = body.Profession == Profession.WoodFarmer;
			if (!farmer)
			{
				if (body.Stewardship < 0.3f) return;
				if (Main.rand.NextFloat() > body.Stewardship) return;
			}
			replants.Add((p, Main.GameUpdateCount + 180)); // wait for the tree to finish falling
		}

		void ProcessReplants()
		{
			for (int i = replants.Count - 1; i >= 0; i--)
			{
				var (p, due) = replants[i];
				if (Main.GameUpdateCount < due) continue;
				replants.RemoveAt(i);
				if (Npc.Distance(new Vector2(p.X * 16, p.Y * 16)) > 16 * 14) continue; // wandered off, forgot about it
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

			Point? target = Nearest(Memory.Trees, Npc.Center.X);
			if (target == null)
			{
				// Nothing in sight: head for the general area where I remember seeing woods.
				if (Memory.Regions.TryBest(ResourceKind.Forest, Npc.Center, out Point region))
				{
					Vector2 c = RegionMemory.CenterOf(region);
					if (Math.Abs(c.X - Npc.Center.X) > 16 * 15) { WalkTowards(c.X); return false; }
					Memory.Regions.Weaken(region, ResourceKind.Forest); // got there, nothing's left
					return false;
				}
				return DoExplore();
			}

			if (WalkAndChop(target.Value)) ScheduleReplant(target.Value);
			return false;
		}

		bool DoFarm()
		{
			Point farm = body.FarmCenter ?? (body.HasHome
				? new Point((int)(body.HomePosition.X / 16f), (int)(body.HomePosition.Y / 16f))
				: new Point((int)(Npc.Center.X / 16f), (int)(Npc.Center.Y / 16f)));
			body.FarmCenter = farm;

			Memory.FarmSaplings.RemoveAll(p => { Tile t = Main.tile[p.X, p.Y]; return !(t.HasTile && (t.TileType == TileID.Saplings || t.TileType == TileID.Trees)); });

			// 1. harvest mature trees (unless wood is piling up)
			if (body.CountItem(ItemID.Wood) < FarmWoodCeiling)
			{
				foreach (Point p in Memory.FarmSaplings.Items.ToList())
				{
					if (!IsTreeBase(p.X, p.Y)) continue;
					if (WalkAndChop(p)) { Memory.FarmSaplings.Remove(p); ScheduleReplant(p); }
					return false;
				}
			}

			// 2. plant new saplings in a row, ~5 tiles apart, alternating either side of the farm centre
			int target = body.Profession == Profession.WoodFarmer ? 8 : 3;
			if (Memory.FarmSaplings.Count < target && body.CountItem(ItemID.Acorn) > 0)
			{
				for (int i = 0; i < target * 2; i++)
				{
					int x = farm.X + (i % 2 == 0 ? i / 2 : -(i / 2 + 1)) * 5;
					if (Memory.FarmSaplings.Items.Any(s => Math.Abs(s.X - x) < 4)) continue;
					int s = HousePlanner.FindSurface(x, farm.Y);
					if (s < 0 || Main.tile[x, s].TileType != TileID.Grass) continue;

					if (Math.Abs(x * 16 + 8 - Npc.Center.X) > 48f) { WalkTowards(x * 16 + 8); return false; }
					Stop();
					if (actionCooldown == 0)
					{
						if (TryPlantSapling(x, s - 1)) { body.TryConsume(ItemID.Acorn, 1); Memory.FarmSaplings.Add(new Point(x, s - 1)); }
						actionCooldown = 60;
					}
					return false;
				}
			}

			// 3. nothing to do right now: potter around the farm while the trees grow
			WalkTowards(farm.X * 16f + (float)Math.Sin(Main.GameUpdateCount / 200f) * 160f, 0.8f);
			return ++hobbyTicks > 600;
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
				default: // combat classes patrol, builders/merchants potter near home
					float centre = body.HasHome ? body.HomePosition.X : Npc.Center.X;
					WalkTowards(centre + (float)Math.Sin(Main.GameUpdateCount / 120f) * 160f, 0.8f);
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
			Point? ore = Nearest(Memory.Ores, Npc.Center.X);
			if (ore == null) { GoToRemembered(ResourceKind.Ore); return false; }
			Point p = ore.Value;
			Vector2 w = new(p.X * 16 + 8, p.Y * 16 + 8);
			if (!Main.tile[p.X, p.Y].HasTile) { Memory.Ores.Remove(p); return false; }
			if (Npc.Distance(w) > 56f) { WalkTowards(w.X); return false; } // no pathfinding yet: walks horizontally only
			Stop();
			if (actionCooldown == 0) { WorldGen.KillTile(p.X, p.Y); Memory.Ores.Remove(p); actionCooldown = 40; }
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
			float wx = p.X * 16 + 8;
			if (Math.Abs(wx - Npc.Center.X) > 32f) { WalkTowards(wx); return false; }
			Stop();
			if (actionCooldown == 0)
			{
				WorldGen.KillTile(p.X, p.Y, false, false, true);
				Memory.Herbs.Remove(p);
				if (Main.rand.NextBool(4)) body.AddItem(Terrarian.MakeItem(Main.rand.NextBool() ? ItemID.Mushroom : ItemID.Daybloom, 1));
				actionCooldown = 50;
			}
			return false;
		}

		// ============================== building ==============================
		bool DoBuildHouse()
		{
			if (Memory.Plan == null)
			{
				if (planRetry > 0) { planRetry--; return DoExplore(); }
				HousePlan plan = HousePlanner.TryPlan(EffectiveStyle(), (int)(Npc.Center.X / 16f), (int)(Npc.Bottom.Y / 16f));
				if (plan == null) { planFailures++; planRetry = 200; return DoExplore(); } // no luck here: look elsewhere, then lower standards
				Memory.Plan = plan;
				return false;
			}

			HousePlan p = Memory.Plan;
			if (p.Queue.Count == 0)
			{
				body.SetHome(p.Home);
				if (body.Profession == Profession.WoodFarmer && body.FarmCenter == null)
					body.FarmCenter = new Point((int)(p.Home.X / 16f), (int)(p.Home.Y / 16f));
				Memory.Plan = null;
				planFailures = 0;
				Say("Home sweet home!");
				return true;
			}

			BlueprintTile next = p.Queue.Peek();
			int x = p.X + next.RelativeX, y = p.Y + next.RelativeY;
			Vector2 w = new(x * 16 + 8, y * 16 + 8);

			if (Npc.Distance(w) > 16 * 10) { WalkTowards(w.X); return false; }
			Stop();
			if (actionCooldown > 0) return false;
			if (!WorldGen.InWorld(x, y, 10)) { p.Queue.Dequeue(); return false; }

			Tile tile = Main.tile[x, y];
			if (next.TileID == HousePlanner.Dig)
			{
				p.Queue.Dequeue();
				if (tile.HasTile) { WorldGen.KillTile(x, y); actionCooldown = 4; } // dirt etc. drops and gets picked up
				return false;
			}
			if (tile.HasTile) { p.Queue.Dequeue(); return false; }

			int material = MaterialFor(next.TileID);
			if (material > 0 && !body.TryConsume(material, 1)) return true; // out of materials: go gather, plan is kept

			p.Queue.Dequeue();
			actionCooldown = 4;
			if (HousePlanner.Furniture.Contains(next.TileID)) WorldGen.PlaceObject(x, y, next.TileID, true, 0, 0, -1, Npc.direction);
			else WorldGen.PlaceTile(x, y, next.TileID, true, true, -1, 0);
			return false;
		}

		static int MaterialFor(ushort tile) => tile switch
		{
			TileID.WoodBlock or TileID.Platforms => ItemID.Wood,
			TileID.Stone => ItemID.StoneBlock,
			_ => -1, // furniture, torches and dirt foundations are free for now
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
				if (coin > 0) // any denomination goes straight into the purse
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
	}
}
