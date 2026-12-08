using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terrarians.Common.AI;
using Terrarians.Common.UI;
using Terrarians.Content.Items;
using Terrarians.Helper;

namespace Terrarians.Content.NPCs
{
	// Single-player mod: no multiplayer sync code anywhere. Rendering lives in Terrarian.Draw.cs.
	public partial class Terrarian : ModNPC
	{
		public const int InventorySize = 100;
		static readonly string[] NameBank = { "Ailany", "Julieanna", "Maeve", "Esme", "Isolde", "Mabel", "Daphne", "Isla", "Freya", "Lucy", "Clara", "Amy", "Eloise", "Seraphina", "Phoebe", "Tracey", "Deenie", "Elowen", "Claire", "Riley" };

		static AnimationData idleAnim;
		static readonly Dictionary<LimbID, Asset<Texture2D>> limbTextures = new();

		public Guid Id = Guid.NewGuid();
		public int Physical, Intelligence, Wealth;           // 1..10
		public float Stewardship;                             // 0 = couldn't care less about nature, 1 = devoted steward
		public float Courage;                                 // 0 = runs from everything, 1 = fearless. Combat lifestyles are never below 0.55
		public float Sociability;                             // 0 = deeply introverted, 1 = loves company
		public float PlayerAffinity;                          // how much this Terrarian likes the player (-1..1)
		public float Social => Intelligence * 0.5f + Wealth * 0.5f;
		public Lifestyle Lifestyle;
		public Profession Profession;
		public HouseStyle HouseStyle;
		public long Money;                                    // copper
		public bool HasHome;
		public Vector2 HomePosition;
		public Point? FarmCenter;
		public int HouseTier;                                 // 0 = wood, 1 = stone brick (richer, smarter Terrarians)
		public Rectangle HomeBounds;                          // tiles of the finished home (claimed in HomeRegistry)
		/// <summary>Most Terrarians build a normal house when there is flat, roomy land; miners often do not.</summary>
		public bool PrefersSurface => Lifestyle != Lifestyle.Miner && (Id.GetHashCode() & 0x7fffffff) % 100 < 85;
		public Item[] Inventory;
		public TerrarianMind Mind;
		public bool IsTalking;                                // true while the interaction panel is open for this Terrarian

		int frameIndex;
		float frameTimer;

		public override string Texture => "Terrarians/Assets/Terrarian1/Head"; // placeholder for bestiary/map only

		public override void SetStaticDefaults()
		{
			Main.npcFrameCount[Type] = 1;
			if (Main.dedServ) return;
			foreach (var kvp in TerrarianRig.Rig)
				limbTextures[kvp.Key] = ModContent.Request<Texture2D>(kvp.Value.TexturePath);
			LoadAnimation();
			RigTuning.Load(Mod);
		}

		public override void Unload() { idleAnim = null; limbTextures.Clear(); RigTuning.Unload(); }

		void LoadAnimation()
		{
			const string path = "Assets/Animations/IdleAnimation.json";
			if (!Mod.FileExists(path)) { Mod.Logger.Warn($"Animation file missing from mod package: {path}"); return; }
			try { idleAnim = JsonConvert.DeserializeObject<AnimationData>(Encoding.UTF8.GetString(Mod.GetFileBytes(path)).TrimStart('\uFEFF')); }
			catch (Exception ex) { Mod.Logger.Error($"Failed to parse {path}: {ex.Message}"); }
		}

		public override void SetDefaults()
		{
			NPC.width = 18;
			NPC.height = 40;
			NPC.HitSound = SoundID.NPCHit1;
			NPC.DeathSound = SoundID.NPCDeath2;
			NPC.townNPC = false;
			NPC.friendly = true;
			NPC.aiStyle = -1;
			NPC.noGravity = false;

			Inventory = new Item[InventorySize];
			for (int i = 0; i < Inventory.Length; i++) Inventory[i] = new Item();

			Id = Guid.NewGuid();
			RollTraits();
			ApplyStats(heal: true);
			NPC.GivenName = NameBank[Main.rand.Next(NameBank.Length)];
			Money = Wealth * 200L;
			GiveStarterGear();

			Mind = new TerrarianMind(this);
		}

		void RollTraits()
		{
			Physical = Main.rand.Next(1, 11);
			Intelligence = Main.rand.Next(1, 11);
			Wealth = Main.rand.Next(1, 11);
			Stewardship = Main.rand.NextFloat();
			Courage = Main.rand.NextFloat();
			Sociability = Main.rand.NextFloat();

			var weights = new (Lifestyle l, int w)[]
			{
				(Lifestyle.Melee, Physical), (Lifestyle.Ranger, (Physical + Intelligence) / 2 + 1), (Lifestyle.Magic, Intelligence),
				(Lifestyle.Summoner, (Intelligence + Wealth) / 2 + 1), (Lifestyle.Miner, (Wealth + Physical) / 2 + 1),
				(Lifestyle.Builder, (Physical + Intelligence + Wealth) / 3 + 1), (Lifestyle.Angler, 3),
				(Lifestyle.Herbalist, 2 + (int)(Stewardship * 4)), (Lifestyle.Explorer, 3),
				(Lifestyle.Gardener, 1 + (int)(Stewardship * Intelligence)), (Lifestyle.Merchant, Wealth),
			};
			int roll = Main.rand.Next(weights.Sum(x => x.w));
			foreach (var (l, w) in weights) { if ((roll -= w) < 0) { Lifestyle = l; break; } }

			if (LifestyleInfo.IsCombat(Lifestyle)) Courage = Math.Max(Courage, 0.55f); // fighters aren't cowards
			if (Lifestyle == Lifestyle.Merchant) Sociability = Math.Max(Sociability, 0.6f);

			Profession = Stewardship >= 0.7f && (Lifestyle == Lifestyle.Gardener || Main.rand.NextBool(3)) ? Profession.WoodFarmer : Profession.None;

			int r = Main.rand.Next(100);
			if (Lifestyle == Lifestyle.Miner && Main.rand.NextBool()) HouseStyle = HouseStyle.Underground;
			else HouseStyle = r < (Lifestyle == Lifestyle.Builder ? 90 : 80) ? HouseStyle.Surface : r < 93 ? HouseStyle.Hillside : HouseStyle.Underground;
			HouseTier = Wealth + Intelligence >= 13 && Main.rand.NextFloat() < 0.6f ? 1 : 0; // the well-off and clever build in brick
		}

		/// <summary>Everyone owns torches (they can't see in the dark). Fighters start with a weapon matching their style.</summary>
		void GiveStarterGear()
		{
			AddItem(MakeItem(ItemID.Torch, 5 + Wealth * 2));
			if (Lifestyle == Lifestyle.Miner && Main.rand.NextBool(3)) AddItem(MakeItem(ItemID.MiningHelmet, 1));
			if (Profession == Profession.WoodFarmer || Lifestyle == Lifestyle.Gardener) AddItem(MakeItem(ItemID.Acorn, 5));
			if (Wealth >= 5 && Main.rand.NextBool()) AddItem(MakeItem(ItemID.CopperAxe, 1)); // tools make chopping faster

			switch (Lifestyle)
			{
				case Lifestyle.Melee: AddItem(MakeItem(ItemID.CopperShortsword, 1)); break;
				case Lifestyle.Ranger: AddItem(MakeItem(ItemID.WoodenBow, 1)); AddItem(MakeItem(ItemID.WoodenArrow, 40)); break;
				case Lifestyle.Magic:
				case Lifestyle.Summoner: AddItem(MakeItem(ModContent.ItemType<ApprenticeWand>(), 1)); break;
			}
		}

		public void ApplyStats(bool heal)
		{
			NPC.lifeMax = 100 + 20 * Physical;
			if (heal) NPC.life = NPC.lifeMax;
			NPC.damage = Physical * 2;
			NPC.defense = Physical;
			NPC.lifeRegen = 1 + Physical;
			NPC.knockBackResist = Math.Max(0.1f, 1f - 0.08f * Physical);
			NPC.value = 60f * Wealth * Wealth;
		}

		public override bool CheckActive() => false;
		public override bool? CanBeHitByItem(Player player, Item item) => true;

		public override void AI() => Mind.Update();

		public override void PostAI()
		{
			if (Main.dedServ || idleAnim?.Frames == null || idleAnim.Frames.Count == 0) return;
			frameTimer += 1f / 60f;
			float dur = Math.Max(0.01f, idleAnim.Frames[frameIndex % idleAnim.Frames.Count].durationToNextFrame);
			if (frameTimer >= dur) { frameTimer -= dur; frameIndex = (frameIndex + 1) % idleAnim.Frames.Count; }
		}

		// ---------------- Being hit by the player ----------------
		public override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone)
		{
			PlayerAffinity = Math.Max(-1f, PlayerAffinity - 0.35f);
			Mind.OnHitByPlayer(player);
		}

		// ---------------- Items: tools, weapons, ammo ----------------
		/// <summary>Best axe power (Item.axe) in the inventory; 0 = bare hands.</summary>
		public int AxePower
		{
			get { int best = 0; foreach (Item it in Inventory) if (!it.IsAir && it.axe > best) best = it.axe; return best; }
		}

		public Item FindAmmo(int ammoType)
		{
			foreach (Item it in Inventory) if (!it.IsAir && it.ammo == ammoType && it.stack > 0) return it;
			return null;
		}

		/// <summary>The strongest weapon of this Terrarian's preferred style that they can actually use right now. null = bare hands.</summary>
		public Item PreferredWeapon()
		{
			DamageClass cls = Lifestyle switch
			{
				Lifestyle.Ranger => DamageClass.Ranged,
				Lifestyle.Magic or Lifestyle.Summoner => DamageClass.Magic,
				_ => DamageClass.Melee,
			};
			Item best = null;
			foreach (Item it in Inventory)
			{
				if (it.IsAir || it.damage <= 0 || it.pick > 0 || it.axe > 0 || it.hammer > 0 || it.ammo > 0 || it.consumable) continue;
				if (!it.CountsAsClass(cls)) continue;
				if (it.useAmmo > 0 && FindAmmo(it.useAmmo) == null) continue;
				if (best == null || it.damage > best.damage) best = it;
			}
			return best;
		}

		public int CountItem(int type)
		{
			int n = 0;
			foreach (Item it in Inventory) if (!it.IsAir && it.type == type) n += it.stack;
			return n;
		}

		public bool TryConsume(int type, int amount)
		{
			if (CountItem(type) < amount) return false;
			foreach (Item it in Inventory)
			{
				if (it.IsAir || it.type != type) continue;
				int take = Math.Min(amount, it.stack);
				it.stack -= take;
				amount -= take;
				if (it.stack <= 0) it.TurnToAir();
				if (amount == 0) break;
			}
			return true;
		}

		/// <summary>True if the whole stack fit; otherwise incoming.stack is reduced to the leftover.</summary>
		public bool AddItem(Item incoming)
		{
			int remaining = incoming.stack;
			foreach (Item slot in Inventory)
			{
				if (slot.IsAir || slot.type != incoming.type || slot.stack >= slot.maxStack) continue;
				int move = Math.Min(slot.maxStack - slot.stack, remaining);
				slot.stack += move;
				remaining -= move;
				if (remaining <= 0) return true;
			}
			for (int i = 0; i < Inventory.Length; i++)
			{
				if (!Inventory[i].IsAir) continue;
				Item copy = incoming.Clone();
				copy.stack = Math.Min(copy.maxStack, remaining);
				Inventory[i] = copy;
				remaining -= copy.stack;
				if (remaining <= 0) return true;
			}
			incoming.stack = remaining;
			return false;
		}

		public static Item MakeItem(int type, int stack)
		{
			Item it = new Item();
			it.SetDefaults(type);
			it.stack = stack;
			return it;
		}

		public void SetHome(Vector2 pos) { HasHome = true; HomePosition = pos; }

		// ---------------- Death ----------------
		public override void OnKill()
		{
			var src = NPC.GetSource_Death();
			foreach (Item it in Inventory)
			{
				if (!it.IsAir) Item.NewItem(src, NPC.getRect(), it.type, it.stack);
				it.TurnToAir();
			}
			int[] coins = Utils.CoinsSplit(Money);
			int[] ids = { ItemID.CopperCoin, ItemID.SilverCoin, ItemID.GoldCoin, ItemID.PlatinumCoin };
			for (int i = 0; i < 4; i++) if (coins[i] > 0) Item.NewItem(src, NPC.getRect(), ids[i], coins[i]);
			Money = 0;
		}

		// ---------------- Interaction ----------------
		// Opened by TerrarianInteractionPlayer (right-click). Vanilla chat is deliberately off.
		public override bool CanChat() => false;

		/// <summary>Terrarians have a say: they can refuse, or run away, depending on how they feel and what they are doing.</summary>
		public bool WillTalkTo(Player p, out string line)
		{
			line = "";
			if (Mind.UnderAttack > 0 || Mind.Goal == TerrarianGoal.Defend || Mind.Goal == TerrarianGoal.Flee)
			{ line = "Not now - trouble!"; return false; }

			if (PlayerAffinity < -0.4f)
			{
				line = "Get away from me!";
				Mind.Flee(p.Center, 300);
				return false;
			}

			float refuse = 0f;
			if (Sociability < 0.2f) refuse += 0.6f - PlayerAffinity * 0.5f;             // super introverted
			if (Mind.Goal == TerrarianGoal.BuildHouse && !HasHome) refuse += 0.3f;      // busy sheltering
			if (Main.rand.NextFloat() < refuse)
			{
				line = Sociability < 0.2f ? "I'd rather be alone." : "Can't talk - I've got a house to build.";
				return false;
			}
			return true;
		}

		public void TryOpenInteraction(Player p)
		{
			if (!WillTalkTo(p, out string line)) { Mind.Say(line); return; }
			PlayerAffinity = Math.Min(1f, PlayerAffinity + 0.01f);
			ModContent.GetInstance<TerrarianUISystem>().Open(this);
		}

		public void EndInteraction()
		{
			if (!IsTalking) return;
			ModContent.GetInstance<TerrarianUISystem>().Close();
			IsTalking = false;
		}

		// ---------------- World persistence (used by TerrarianSystem) ----------------
		public TagCompound SaveState()
		{
			var inv = new List<TagCompound>();
			for (int i = 0; i < Inventory.Length; i++)
				if (!Inventory[i].IsAir) inv.Add(new TagCompound { ["slot"] = i, ["item"] = ItemIO.Save(Inventory[i]) });

			var tag = new TagCompound
			{
				["id"] = Id.ToString(), ["x"] = NPC.position.X, ["y"] = NPC.position.Y,
				["phys"] = Physical, ["int"] = Intelligence, ["wealth"] = Wealth, ["steward"] = Stewardship, ["affinity"] = PlayerAffinity,
				["courage"] = Courage, ["sociable"] = Sociability,
				["lifestyle"] = (int)Lifestyle, ["profession"] = (int)Profession, ["houseStyle"] = (int)HouseStyle,
				["name"] = NPC.GivenName ?? "", ["money"] = Money,
				["tier"] = HouseTier, ["hb"] = new List<int> { HomeBounds.X, HomeBounds.Y, HomeBounds.Width, HomeBounds.Height },
				["hasHome"] = HasHome, ["homeX"] = HomePosition.X, ["homeY"] = HomePosition.Y,
				["hasFarm"] = FarmCenter.HasValue, ["farmX"] = FarmCenter?.X ?? 0, ["farmY"] = FarmCenter?.Y ?? 0,
				["inv"] = inv,
			};
			Mind.Save(tag); // regions, half-built house plan, relationships, farm saplings...
			return tag;
		}

		public void LoadState(TagCompound tag)
		{
			if (Guid.TryParse(tag.GetString("id"), out var g)) Id = g;
			Physical = tag.GetInt("phys"); Intelligence = tag.GetInt("int"); Wealth = tag.GetInt("wealth");
			Stewardship = tag.GetFloat("steward"); PlayerAffinity = tag.GetFloat("affinity");
			if (tag.ContainsKey("courage")) { Courage = tag.GetFloat("courage"); Sociability = tag.GetFloat("sociable"); } // older saves keep the rolled values
			Lifestyle = (Lifestyle)tag.GetInt("lifestyle"); Profession = (Profession)tag.GetInt("profession"); HouseStyle = (HouseStyle)tag.GetInt("houseStyle");
			NPC.GivenName = tag.GetString("name");
			Money = tag.GetLong("money");
			HasHome = tag.GetBool("hasHome");
			HomePosition = new Vector2(tag.GetFloat("homeX"), tag.GetFloat("homeY"));
			FarmCenter = tag.GetBool("hasFarm") ? new Point(tag.GetInt("farmX"), tag.GetInt("farmY")) : null;
			HouseTier = tag.GetInt("tier");
			var hb = tag.GetList<int>("hb");
			if (hb.Count == 4) HomeBounds = new Rectangle(hb[0], hb[1], hb[2], hb[3]);
			if (HasHome && HomeBounds.Width > 0) HomeRegistry.Claim(Id, HomeBounds); // keep neighbours off my plot after a reload
			ApplyStats(heal: true);
			Mind.Load(tag);

			for (int i = 0; i < Inventory.Length; i++) Inventory[i] = new Item(); // drop the starter items rolled in SetDefaults
			foreach (TagCompound entry in tag.GetList<TagCompound>("inv"))
			{
				int slot = entry.GetInt("slot");
				if (slot >= 0 && slot < Inventory.Length) Inventory[slot] = ItemIO.Load(entry.GetCompound("item"));
			}
		}
	}
}
