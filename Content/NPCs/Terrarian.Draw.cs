using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terrarians.Helper;

namespace Terrarians.Content.NPCs
{
	// Rendering for the skeletal rig. Unchanged apart from being split out of Terrarian.cs.
	public partial class Terrarian
	{
		// ---------------- Rendering (your skeletal rig, with fixes) ----------------
		public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
		{
			var frames = idleAnim?.Frames;
			if (frames == null || frames.Count == 0 || limbTextures.Count == 0)
			{
				spriteBatch.Draw(TextureAssets.MagicPixel.Value, NPC.Center - screenPos - new Vector2(9, 20), new Rectangle(0, 0, 18, 40), Color.Red);
				return false;
			}

			int idx = frameIndex % frames.Count;
			AnimFrame a = frames[idx];
			AnimFrame b = frames[(idx + 1) % frames.Count];
			float t = a.durationToNextFrame > 0 ? MathHelper.Clamp(frameTimer / a.durationToNextFrame, 0f, 1f) : 0f;
			t = TerrarianRig.ApplyEasing(t, a.smoothing ?? "linear");

			// Art faces left. When facing right we mirror: flip sprites, X offsets, rotation sign and pivot X.
			bool mirror = NPC.direction > 0;
			float fx = mirror ? -1f : 1f;

			var absPos = new Dictionary<LimbID, Vector2>();
			var absRot = new Dictionary<LimbID, float>();
			var queue = new List<DrawCommand>();

			// Enum order is parent-before-child, which this loop relies on.
			foreach (LimbID id in Enum.GetValues(typeof(LimbID)))
			{
				LimbDef def = TerrarianRig.Rig[id];
				Vector2 off = Vector2.Zero;
				float rot = 0f;
				int z = 0;

				if (a.vectors != null && b.vectors != null &&
					a.vectors.TryGetValue(id.ToString(), out var va) && b.vectors.TryGetValue(id.ToString(), out var vb))
				{
					off = new Vector2(MathHelper.Lerp(va.positionX, vb.positionX, t), MathHelper.Lerp(va.positionY, vb.positionY, t));
					float ra = MathHelper.ToRadians(va.rotation) * (va.rotatingDirection == "counterclockwise" ? -1f : 1f);
					float rb = MathHelper.ToRadians(vb.rotation) * (vb.rotatingDirection == "counterclockwise" ? -1f : 1f);
					rot = MathHelper.Lerp(ra, rb, t);
					z = t < 0.5f ? va.zIndex : vb.zIndex;
				}
				off.X *= fx;
				rot *= fx;
				off *= NPC.scale;

				if (def.Parent == null)
				{
					absPos[id] = NPC.Center - screenPos + off;
					absRot[id] = rot;
				}
				else
				{
					LimbID pid = def.Parent.Value;
					LimbDef pd = TerrarianRig.Rig[pid];
					Vector2 gap = pd.Pivot2 - pd.Pivot1; // where the child's Pivot1 sits relative to the parent's origin
					gap.X *= fx;
					gap *= NPC.scale;
					absPos[id] = absPos[pid] + (gap + off).RotatedBy(absRot[pid]);
					absRot[id] = absRot[pid] + rot;
				}
				queue.Add(new DrawCommand(id, absPos[id], absRot[id], z));
			}

			var ordered = queue.OrderBy(c => c.ZIndex).ToList(); // stable sort, low z = behind
			SpriteEffects effects = mirror ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

			spriteBatch.End();
			spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullCounterClockwise, null, Main.GameViewMatrix.TransformationMatrix);

			foreach (var c in ordered)
			{
				Texture2D tex = limbTextures[c.LimbId].Value;
				Vector2 p1 = TerrarianRig.Rig[c.LimbId].Pivot1;
				// XNA flips the texture content but not the origin, so mirror the origin ourselves.
				Vector2 origin = mirror ? new Vector2(tex.Width - p1.X, p1.Y) : p1;
				spriteBatch.Draw(tex, c.Position, null, drawColor, c.Rotation, origin, NPC.scale, effects, 0f);
			}

			spriteBatch.End();
			spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, RasterizerState.CullCounterClockwise, null, Main.GameViewMatrix.TransformationMatrix);
			return false;
		}

	}
}
