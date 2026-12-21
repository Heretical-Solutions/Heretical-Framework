using System.Collections.Generic;
using UnityEngine;

namespace HereticalSolutions.MSDF.Unity
{
	/// <summary>Per-sprite-atlas material instances (each carries its atlas texture).</summary>
	internal static class SpriteMaterialCache
	{
		private static readonly Dictionary<MSDFSpriteAtlasAsset, Material> _cache =
			new Dictionary<MSDFSpriteAtlasAsset, Material>();

		public static Material Get(MSDFSpriteAtlasAsset atlas)
		{
			if (atlas == null)
				return null;

			if (_cache.TryGetValue(atlas, out var material) && material != null)
				return material;

			var template = MSDFTextResources.SharedSpriteMaterial;
			if (template == null)
				return null;

			material = new Material(template)
			{
				name = $"MSDFV2Sprite ({atlas.name})",
				hideFlags = HideFlags.HideAndDontSave
			};
			if (atlas.Texture != null)
				material.SetTexture(Shader.PropertyToID("_MainTex"), atlas.Texture);

			_cache[atlas] = material;
			return material;
		}
	}
}
