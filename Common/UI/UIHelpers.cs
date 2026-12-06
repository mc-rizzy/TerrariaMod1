using System;
using Microsoft.Xna.Framework;
using Terraria.GameContent.UI.Elements;
using Terraria.UI;

namespace Terrarians.Common.UI
{
	public static class UIHelpers
	{
		public static UIText Text(UIElement parent, string text, float left, float top, float scale = 0.85f)
		{
			var t = new UIText(text, scale);
			t.Left.Set(left, 0f);
			t.Top.Set(top, 0f);
			parent.Append(t);
			return t;
		}

		public static UITextPanel<string> Button(UIElement parent, string label, float left, float top, float width, Action onClick, float height = 30f)
		{
			var b = new UITextPanel<string>(label, 0.8f);
			b.Left.Set(left, 0f);
			b.Top.Set(top, 0f);
			b.Width.Set(width, 0f);
			b.Height.Set(height, 0f);
			b.OnLeftClick += (_, _) => onClick();
			b.OnMouseOver += (_, _) => b.BackgroundColor = new Color(73, 94, 171);
			b.OnMouseOut += (_, _) => b.BackgroundColor = new Color(63, 82, 151) * 0.7f;
			parent.Append(b);
			return b;
		}
	}
}
