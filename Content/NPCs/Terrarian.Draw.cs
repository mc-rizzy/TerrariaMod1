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
	// Rendering for the skeletal rig. All pivots/anchors come from RigTuning (editable live with /rigedit).
	// The root is positioned so the lowest opaque pixel of the rest pose lands on the bottom of the hitbox.
	public partial class Terrarian
	{
		public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
		{
			var frames = idleAnim?.Frames;
			if (frames == null || frames.Count == 0 || limbTextures.Count == 0)
			{
				spriteBatch.Draw(TextureAssets.MagicPixel.Value, NPC.Center - screenPos - new Vector2(9, 20), new Rectangle(0, 0, 18, 40), Color.Red);
				return false;
			}
			if (!RigTuning.IsBuilt) RigTuning.Build(id => limbTextures[id].Value);
			float sc = NPC.scale * RigTuning.Scale; // auto-fitted so the sprite matches the hitbox

			int idx = frameIndex % frames.Count;
			AnimFrame a = frames[idx];
			AnimFrame b = frames[(idx + 1) % frames.Count];
			float t = a.durationToNextFrame > 0 ? MathHelper.Clamp(frameTimer / a.durationToNextFrame, 0f, 1f) : 0f;
			t = TerrarianRig.ApplyEasing(t, a.smoothing ?? "linear");

			bool mirror = NPC.direction > 0;   // art faces left
			float fx = mirror ? -1f : 1f;
			Vector2 rootScreen = NPC.Bottom + new Vector2(0f, NPC.gfxOffY) - screenPos - new Vector2(0f, RigTuning.RestFootDrop * sc);

			var absPos = new Dictionary<LimbID, Vector2>();
			var absRot = new Dictionary<LimbID, float>();
			var queue = new List<DrawCommand>();

			foreach (LimbID id in Enum.GetValues(typeof(LimbID))) // enum order is parent-before-child
			{
				LimbDef def = TerrarianRig.Rig[id];
				Vector2 off = Vector2.Zero;
				float rot = 0f;
				int z = 0;

				if (a.vectors != null && b.vectors != null &&
					a.vectors.TryGetValue(id.ToString(), out var va) && b.vectors.TryGetValue(id.ToString(), out var vb))
				{
					z = t < 0.5f ? va.zIndex : vb.zIndex;
					if (!RigTuning.FreezePose) // "rest pose" in the editor: no animation offsets, so pivots can be judged cleanly
					{
						off = new Vector2(MathHelper.Lerp(va.positionX, vb.positionX, t), MathHelper.Lerp(va.positionY, vb.positionY, t));
						float ra = MathHelper.ToRadians(va.rotation) * (va.rotatingDirection == "counterclockwise" ? -1f : 1f);
						float rb = MathHelper.ToRadians(vb.rotation) * (vb.rotatingDirection == "counterclockwise" ? -1f : 1f);
						rot = MathHelper.Lerp(ra, rb, t);
					}
				}
				off.X *= fx;
				rot *= fx;
				off *= sc;

				if (def.Parent == null)
				{
					absPos[id] = rootScreen + off;
					absRot[id] = rot;
				}
				else
				{
					LimbID pid = def.Parent.Value;
					Vector2 gap = RigTuning.Anchor(id) - RigTuning.Pivot1(pid); // child's attach point relative to the parent's origin
					gap.X *= fx;
					gap *= sc;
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
				Vector2 p1 = RigTuning.Pivot1(c.LimbId);
				Vector2 origin = mirror ? new Vector2(tex.Width - p1.X, p1.Y) : p1; // XNA flips content, not the origin
				spriteBatch.Draw(tex, c.Position, null, drawColor, c.Rotation, origin, sc, effects, 0f);
			}

			if (RigTuning.ShowDebug)
			{
				Texture2D px = TextureAssets.MagicPixel.Value;
				foreach (var c in ordered)
				{
					int h = (int)c.LimbId * 37 % 256;
					spriteBatch.Draw(px, c.Position - new Vector2(2, 2), new Rectangle(0, 0, 4, 4), new Color(255 - h, h, 128 + h / 2));
				}
				Vector2 tl = NPC.position - screenPos;
				Color box = Color.Lime * 0.8f;
				spriteBatch.Draw(px, tl, new Rectangle(0, 0, NPC.width, 1), box);
				spriteBatch.Draw(px, tl + new Vector2(0, NPC.height - 1), new Rectangle(0, 0, NPC.width, 1), box);
				spriteBatch.Draw(px, tl, new Rectangle(0, 0, 1, NPC.height), box);
				spriteBatch.Draw(px, tl + new Vector2(NPC.width - 1, 0), new Rectangle(0, 0, 1, NPC.height), box);
			}

			spriteBatch.End();
			spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, RasterizerState.CullCounterClockwise, null, Main.GameViewMatrix.TransformationMatrix);
			return false;
		}
	}
}
