using UnityEngine;

namespace HereticalSolutions.MSDF.Unity
{
	/// <summary>
	/// Creation helpers for <see cref="MSDFTextComponent"/>. Every parameter is honored
	/// (the legacy factory silently ignored its fontSize argument).
	/// </summary>
	public static class MSDFTextFactory
	{
		public static MSDFTextComponent Create(
			GameObject target,
			MSDFFontAsset font,
			string text = "",
			float? fontSize = null,
			Color? color = null)
		{
			var component = target.GetComponent<MSDFTextComponent>();
			if (component == null)
				component = target.AddComponent<MSDFTextComponent>();

			component.FontAsset = font;

			if (fontSize.HasValue)
				component.FontSize = fontSize.Value;
			else if (font != null)
				component.FontSize = 0f; // 0 → design size

			if (color.HasValue)
				component.SetTextAndColor(text, color.Value);
			else
				component.Text = text;

			component.MarkDirty();
			component.RebuildIfDirty();
			return component;
		}

		/// <summary>Creates a new GameObject with an MSDFTextComponent as a child of a parent.</summary>
		public static MSDFTextComponent CreateChild(
			Transform parent,
			MSDFFontAsset font,
			string text = "",
			float? fontSize = null,
			Color? color = null,
			string name = "MSDFText")
		{
			var go = new GameObject(name);
			go.transform.SetParent(parent, false);
			return Create(go, font, text, fontSize, color);
		}
	}
}
