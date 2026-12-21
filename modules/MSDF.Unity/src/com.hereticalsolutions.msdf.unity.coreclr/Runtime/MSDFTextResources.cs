using UnityEngine;

namespace HereticalSolutions.MSDF.Unity
{
	/// <summary>
	/// Shared default material for MSDF V2 text, loaded from
	/// <c>Resources/MSDFV2Text.mat</c>-equivalent shader
	/// <c>HereticalSolutions/MSDFV2/Text</c>. Null until the shader exists (Stage 5);
	/// components stay functional and simply render nothing.
	/// </summary>
	internal static class MSDFTextResources
	{
		private static Material _sharedMaterial;

		private static bool _searched;

		public static Material SharedMaterial
		{
			get
			{
				if (!_searched)
				{
					_searched = true;
					var shader = Shader.Find("HereticalSolutions/MSDFV2/Text");
					if (shader != null)
					{
						_sharedMaterial = new Material(shader)
						{
							name = "MSDFV2Text (Shared)",
							hideFlags = HideFlags.HideAndDontSave
						};
					}
				}
				return _sharedMaterial;
			}
		}

		private static Material _sharedSpriteMaterial;

		/// <summary>Sprite submesh material (unlit transparent, full color).</summary>
		public static Material SharedSpriteMaterial
		{
			get
			{
				if (_sharedSpriteMaterial == null)
				{
					var shader = Shader.Find("HereticalSolutions/MSDFV2/Sprite");
					if (shader != null)
					{
						_sharedSpriteMaterial = new Material(shader)
						{
							name = "MSDFV2Sprite (Shared)",
							hideFlags = HideFlags.HideAndDontSave
						};
					}
				}
				return _sharedSpriteMaterial;
			}
		}
	}
}
