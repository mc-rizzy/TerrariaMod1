using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terrarians.Content.Projectiles
{
	// Needs art: Content/Projectiles/TerrarianBolt.png (placeholder included).
	/// <summary>Small magic bolt fired by the Apprentice Wand, by players and by Terrarians alike.</summary>
	public class TerrarianBolt : ModProjectile
	{
		public override void SetDefaults()
		{
			Projectile.width = 10;
			Projectile.height = 10;
			Projectile.friendly = true;
			Projectile.hostile = false;
			Projectile.DamageType = DamageClass.Magic;
			Projectile.penetrate = 1;
			Projectile.timeLeft = 90;
			Projectile.tileCollide = true;
			Projectile.ignoreWater = true;
		}

		public override void AI()
		{
			Projectile.rotation = Projectile.velocity.ToRotation();
			Lighting.AddLight(Projectile.Center, 0.25f, 0.45f, 0.9f);
			if (Main.rand.NextBool(3)) Dust.NewDust(Projectile.position, Projectile.width, Projectile.height, DustID.BlueTorch);
		}

		public override void OnKill(int timeLeft)
		{
			for (int i = 0; i < 8; i++) Dust.NewDust(Projectile.position, Projectile.width, Projectile.height, DustID.BlueTorch);
			SoundEngine.PlaySound(SoundID.Item10, Projectile.position);
		}
	}
}
