using System;

namespace HereticalSolutions.AnimationRetargeting.Serialization
{
	/// <summary>
	/// DTO for a
	/// <see cref="HereticalSolutions.AnimationRetargeting.Mapping.RootMotionSettings"/>:
	/// root motion handling settings of a mapping profile. Primitive
	/// fields only; <see cref="Mode"/> is a string (ordinal,
	/// case-sensitive: <c>"Keep"</c>, <c>"InPlace"</c> or
	/// <c>"ExtractToRoot"</c>).
	/// </summary>
	[Serializable]
	public sealed class RootMotionSettingsDto
	{
		/// <summary>Root motion handling mode (ordinal, case-sensitive).</summary>
		public string Mode;

		/// <summary>Scale weight of the horizontal (X/Z) hips delta.</summary>
		public float HorizontalScale;

		/// <summary>Scale weight of the vertical (Y) hips delta.</summary>
		public float VerticalScale;
	}
}
