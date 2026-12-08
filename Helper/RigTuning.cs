using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ModLoader;

namespace Terrarians.Helper
{
	public class RigEntry { public float[] anchor; public float[] pivot; }

	/// <summary>
	/// Everything about how limbs line up, editable without recompiling.
	///  pivot  = the limb's OWN joint (px on its texture); this is where the sprite is rotated and pinned.
	///  anchor = where on the PARENT's texture this limb is attached.
	/// Load order: built-in rig (TerrarianRig.cs) -> auto estimate from the art -> Assets/Animations/RigAnchors.json (ships with the mod)
	/// -> [tModLoader folder]/Terrarians/RigTuning.json (written by /rigedit; wins, so you can tune live and copy it into the mod later).
	/// </summary>
	public static class RigTuning
	{
		public static bool ShowDebug, FreezePose;
		public static float RestFootDrop;
		/// <summary>Sprite scale. 0 override = auto: shrink/grow the art so the standing body is about as tall as the hitbox (so clicking, doors and reach all line up).</summary>
		public static float FitScale = 1f, ScaleOverride;
		public const float TargetHeight = 46f;
		public static float Scale => ScaleOverride > 0f ? ScaleOverride : FitScale;

		static bool built;
		static readonly Dictionary<LimbID, Vector2> auto = new(), anchorOv = new(), pivotOv = new();
		static readonly Dictionary<LimbID, Rectangle> bounds = new();

		public static string UserFile => Path.Combine(Main.SavePath, "Terrarians", "RigTuning.json");
		public static bool IsBuilt => built;
		public static void Invalidate() => built = false;

		public static Vector2 Pivot1(LimbID id) => pivotOv.TryGetValue(id, out Vector2 v) ? v : TerrarianRig.Rig[id].Pivot1;

		public static Vector2 Anchor(LimbID id)
		{
			if (anchorOv.TryGetValue(id, out Vector2 v)) return v;
			if (auto.TryGetValue(id, out v)) return v;
			return TerrarianRig.Rig[TerrarianRig.Rig[id].Parent.Value].Pivot2; // chains (arm -> forearm) use the authored Pivot2
		}

		public static void SetAnchor(LimbID id, Vector2 v) { anchorOv[id] = v; Invalidate(); }
		public static void SetPivot(LimbID id, Vector2 v) { pivotOv[id] = v; Invalidate(); }
		public static void ResetLimb(LimbID id) { anchorOv.Remove(id); pivotOv.Remove(id); Invalidate(); }

		// ---------------------------------------------------------------- loading / saving
		public static void Load(Mod mod)
		{
			anchorOv.Clear(); pivotOv.Clear(); ScaleOverride = 0f;
			const string path = "Assets/Animations/RigAnchors.json";
			try { if (mod.FileExists(path)) Apply(Encoding.UTF8.GetString(mod.GetFileBytes(path)).TrimStart('\uFEFF')); }
			catch (Exception ex) { mod.Logger.Error($"Failed to read {path}: {ex.Message}"); }
			try { if (File.Exists(UserFile)) Apply(File.ReadAllText(UserFile)); }
			catch (Exception ex) { mod.Logger.Error($"Failed to read {UserFile}: {ex.Message}"); }
			Invalidate();
		}

		static void Apply(string json)
		{
			foreach (var prop in JObject.Parse(json).Properties())
			{
				if (prop.Name == "_scale") { ScaleOverride = prop.Value.Value<float>(); continue; }
				if (prop.Name.StartsWith("_") || !Enum.TryParse(prop.Name, out LimbID id)) continue; // "_help" etc. are ignored
				RigEntry e = prop.Value.ToObject<RigEntry>();
				if (e?.anchor is { Length: >= 2 }) anchorOv[id] = new Vector2(e.anchor[0], e.anchor[1]);
				if (e?.pivot is { Length: >= 2 }) pivotOv[id] = new Vector2(e.pivot[0], e.pivot[1]);
			}
		}

		/// <summary>Writes EVERY limb's effective values, so the file is a complete, editable description of the rig.</summary>
		public static string ToJson()
		{
			var o = new JObject { ["_help"] = "pivot = limb's own joint (px on its texture). anchor = attach point on the PARENT texture. _scale = sprite scale (omit for auto-fit). Edit with /rigedit or by hand." };
			if (ScaleOverride > 0f) o["_scale"] = ScaleOverride;
			foreach (LimbID id in Enum.GetValues(typeof(LimbID)))
			{
				Vector2 p = Pivot1(id);
				var e = new RigEntry { pivot = new[] { p.X, p.Y } };
				if (TerrarianRig.Rig[id].Parent != null) { Vector2 a = Anchor(id); e.anchor = new[] { a.X, a.Y }; }
				o[id.ToString()] = JObject.FromObject(e);
			}
			return o.ToString(Formatting.Indented);
		}

		public static string Save()
		{
			Directory.CreateDirectory(Path.GetDirectoryName(UserFile));
			File.WriteAllText(UserFile, ToJson());
			return UserFile;
		}

		// ---------------------------------------------------------------- auto estimate + rest pose
		static Rectangle OpaqueBounds(Texture2D tex)
		{
			var px = new Color[tex.Width * tex.Height];
			tex.GetData(px);
			int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
			for (int y = 0; y < tex.Height; y++)
				for (int x = 0; x < tex.Width; x++)
					if (px[y * tex.Width + x].A > 16) { minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y); }
			return maxX < 0 ? new Rectangle(0, 0, tex.Width, tex.Height) : new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1);
		}

		public static void Build(Func<LimbID, Texture2D> texOf)
		{
			if (bounds.Count == 0)
				foreach (LimbID id in Enum.GetValues(typeof(LimbID))) bounds[id] = OpaqueBounds(texOf(id));

			// Side-view guess (art faces left): hips bottom-centre of the lower torso, shoulders just under the top of the upper torso,
			// chest on the front (left) edge. Anything wrong here can be corrected per limb with /rigedit.
			auto.Clear();
			Rectangle lt = bounds[LimbID.LowerTorso], ut = bounds[LimbID.UpperTorso];
			Vector2 hip = new(lt.Center.X, lt.Bottom - 1), shoulder = new(ut.Center.X, ut.Top + 3), chest = new(ut.Left + 3, ut.Top + ut.Height * 0.45f);
			auto[LimbID.UpperLegL] = hip; auto[LimbID.UpperLegR] = hip;
			auto[LimbID.UpperArmL] = shoulder; auto[LimbID.UpperArmR] = shoulder;
			auto[LimbID.LeftBreast] = chest; auto[LimbID.RightBreast] = chest;

			// Rest pose: how far below the root origin the lowest opaque pixel is (used to stand the feet on the hitbox bottom).
			var pos = new Dictionary<LimbID, Vector2>();
			float low = 0f, top = float.MaxValue;
			foreach (LimbID id in Enum.GetValues(typeof(LimbID)))
			{
				LimbDef def = TerrarianRig.Rig[id];
				Vector2 p = def.Parent == null ? Vector2.Zero : pos[def.Parent.Value] + (Anchor(id) - Pivot1(def.Parent.Value));
				pos[id] = p;
				low = Math.Max(low, p.Y + bounds[id].Bottom - Pivot1(id).Y);
				top = Math.Min(top, p.Y + bounds[id].Top - Pivot1(id).Y);
			}
			RestFootDrop = low;
			FitScale = MathHelper.Clamp(TargetHeight / Math.Max(1f, low - top), 0.1f, 2f);
			built = true;
		}

		public static void Unload() { built = false; auto.Clear(); anchorOv.Clear(); pivotOv.Clear(); bounds.Clear(); }
	}
}
