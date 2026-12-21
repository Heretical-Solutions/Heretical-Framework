using System;

namespace HereticalSolutions.AnimationRetargeting.Serialization
{
	/// <summary>
	/// DTO for a
	/// <see cref="HereticalSolutions.AnimationRetargeting.Mapping.BoneMappingEntry"/>:
	/// one source bone → target bone association. Primitive fields only;
	/// <see cref="Confidence"/> is a string (ordinal, case-sensitive:
	/// <c>"Manual"</c>, <c>"High"</c>, <c>"Medium"</c>, <c>"Low"</c> or
	/// <c>"Unmapped"</c>).
	/// </summary>
	[Serializable]
	public sealed class BoneMappingEntryDto
	{
		/// <summary>Stable id of the source bone.</summary>
		public string SourceBoneId;

		/// <summary>
		/// Stable id of the target bone; <c>null</c> when the source bone
		/// is unmapped.
		/// </summary>
		public string TargetBoneId;

		/// <summary>
		/// Confidence of the association (ordinal, case-sensitive).
		/// </summary>
		public string Confidence;

		/// <summary>Partial blending weight (default 1).</summary>
		public float Weight;
	}
}
