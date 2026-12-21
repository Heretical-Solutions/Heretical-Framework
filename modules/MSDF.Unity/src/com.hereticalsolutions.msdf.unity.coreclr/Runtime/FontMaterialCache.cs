using System.Collections.Generic;
using UnityEngine;

namespace HereticalSolutions.MSDF.Unity
{
	/// <summary>
	/// Per-font material instances derived from a shared template, so each submesh gets
	/// its own <c>_MainTex</c>/<c>_PxRange</c> without mutating shared assets.
	/// Instances are HideAndDontSave and cached by font.
	/// </summary>
	internal static class FontMaterialCache
	{
		private static readonly Dictionary<MSDFFontAsset, Material> _cache =
			new Dictionary<MSDFFontAsset, Material>();

		public static Material Get(Material template, MSDFFontAsset font)
		{
			if (template == null || font == null)
				return template;

			if (_cache.TryGetValue(font, out var material) && material != null)
				return material;

			material = new Material(template)
			{
				name = $"MSDFV2Text ({font.name})",
				hideFlags = HideFlags.HideAndDontSave
			};
			material.SetTexture(Shader.PropertyToID("_MainTex"), font.Atlas);
			material.SetFloat(Shader.PropertyToID("_PxRange"), font.PxRange);

			_cache[font] = material;
			return material;
		}
	}
}
