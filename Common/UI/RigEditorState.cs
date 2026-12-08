using System;
using Microsoft.Xna.Framework;
using ReLogic.OS;
using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.ModLoader;
using Terraria.UI;
using Terrarians.Helper;

namespace Terrarians.Common.UI
{
	/// <summary>Pick a limb, nudge its pivot / anchor by 1 px and watch the Terrarian update live. "Save" writes a full RigTuning.json.</summary>
	public class RigEditorState : UIState
	{
		UIPanel root;
		UIElement detail;
		LimbID selected = LimbID.LowerTorso;
		string status = "Stand next to a Terrarian. Turn on Rest pose to judge joints without animation.";

		public override void OnInitialize()
		{
			root = new UIPanel();
			root.Width.Set(540f, 0f);
			root.Height.Set(480f, 0f);
			root.Left.Set(20f, 0f);
			root.VAlign = 0.5f;
			root.SetPadding(10f);
			Append(root);

			UIHelpers.Text(root, "Rig Editor", 0f, 0f, 1f);
			var close = new UITextPanel<string>("X", 0.8f);
			close.Left.Set(-40f, 1f); close.Width.Set(40f, 0f); close.Height.Set(30f, 0f);
			close.OnLeftClick += (_, _) => ModContent.GetInstance<RigEditorSystem>().Close();
			root.Append(close);

			var list = new UIList();
			list.Top.Set(40f, 0f); list.Width.Set(150f, 0f); list.Height.Set(-40f, 1f); list.ListPadding = 3f;
			var bar = new UIScrollbar();
			bar.Top.Set(44f, 0f); bar.Left.Set(156f, 0f); bar.Height.Set(-52f, 1f);
			list.SetScrollbar(bar);
			foreach (LimbID id in Enum.GetValues(typeof(LimbID)))
			{
				var b = new UITextPanel<string>(id.ToString(), 0.7f);
				b.Width.Set(0f, 1f); b.Height.Set(26f, 0f);
				b.OnLeftClick += (_, _) => { selected = id; Rebuild(); };
				list.Add(b);
			}
			root.Append(list);
			root.Append(bar);

			detail = new UIElement();
			detail.Left.Set(190f, 0f); detail.Top.Set(40f, 0f); detail.Width.Set(-190f, 1f); detail.Height.Set(-40f, 1f);
			root.Append(detail);
			Rebuild();
		}

		void NudgeRow(float top, string label, Func<Vector2> get, Action<Vector2> set)
		{
			Vector2 v = get();
			UIHelpers.Text(detail, $"{label}:  {v.X:0.##}, {v.Y:0.##}", 0f, top, 0.8f);
			string[] names = { "X -", "X +", "Y -", "Y +" };
			Vector2[] steps = { new(-1, 0), new(1, 0), new(0, -1), new(0, 1) };
			for (int i = 0; i < 4; i++)
			{
				Vector2 step = steps[i];
				UIHelpers.Button(detail, names[i], i * 58f, top + 26f, 54f, () => { set(get() + step); Rebuild(); }, 28f);
			}
		}

		void Rebuild()
		{
			detail.RemoveAllChildren();
			LimbDef def = TerrarianRig.Rig[selected];
			UIHelpers.Text(detail, $"{selected}   (parent: {(def.Parent?.ToString() ?? "none - root")})", 0f, 0f, 0.85f);

			NudgeRow(30f, "Pivot (limb's own joint)", () => RigTuning.Pivot1(selected), v => RigTuning.SetPivot(selected, v));
			if (def.Parent != null)
				NudgeRow(100f, "Anchor (on parent texture)", () => RigTuning.Anchor(selected), v => RigTuning.SetAnchor(selected, v));
			else
				UIHelpers.Text(detail, "Root limb: no anchor. Its pivot is where the whole body hangs.", 0f, 100f, 0.7f);

			UIHelpers.Button(detail, "Rest pose: " + (RigTuning.FreezePose ? "ON" : "off"), 0f, 175f, 160f, () => { RigTuning.FreezePose = !RigTuning.FreezePose; Rebuild(); });
			UIHelpers.Button(detail, "Dots: " + (RigTuning.ShowDebug ? "ON" : "off"), 170f, 175f, 160f, () => { RigTuning.ShowDebug = !RigTuning.ShowDebug; Rebuild(); });
			UIHelpers.Button(detail, "Reset this limb", 0f, 215f, 160f, () => { RigTuning.ResetLimb(selected); status = $"{selected} reset."; Rebuild(); });
			UIHelpers.Button(detail, "Save file", 170f, 215f, 160f, () =>
			{
				try { status = "Saved: " + RigTuning.Save(); } catch (Exception e) { status = "Save failed: " + e.Message; }
				Rebuild();
			});
			UIHelpers.Button(detail, "Copy JSON", 0f, 255f, 160f, () =>
			{
				try { Platform.Get<IClipboard>().Value = RigTuning.ToJson(); status = "JSON copied. Paste into Assets/Animations/RigAnchors.json"; }
				catch (Exception e) { status = "Copy failed: " + e.Message; }
				Rebuild();
			});
			UIHelpers.Text(detail, $"Sprite scale: {RigTuning.Scale:0.00} ({(RigTuning.ScaleOverride > 0f ? "manual" : "auto-fit")})", 0f, 300f, 0.8f);
			UIHelpers.Button(detail, "Scale -", 0f, 325f, 100f, () => { RigTuning.ScaleOverride = Math.Max(0.1f, RigTuning.Scale - 0.05f); Rebuild(); }, 28f);
			UIHelpers.Button(detail, "Scale +", 106f, 325f, 100f, () => { RigTuning.ScaleOverride = RigTuning.Scale + 0.05f; Rebuild(); }, 28f);
			UIHelpers.Button(detail, "Auto", 212f, 325f, 100f, () => { RigTuning.ScaleOverride = 0f; Rebuild(); }, 28f);
			UIHelpers.Text(detail, status, 0f, 375f, 0.65f);
		}

		public override void Update(GameTime gameTime)
		{
			base.Update(gameTime);
			if (root.ContainsPoint(Main.MouseScreen)) Main.LocalPlayer.mouseInterface = true;
		}
	}
}
