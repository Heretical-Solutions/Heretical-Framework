using System;

namespace HereticalSolutions.AnimationRetargeting.Serialization
{
	/// <summary>
	/// DTO for a
	/// <see cref="HereticalSolutions.AnimationRetargeting.Mapping.BoneMappingProfile"/>:
	/// the persistent source→target bone mapping profile. Primitive
	/// fields only; enums cross the wire as strings inside the nested
	/// DTOs.
	/// </summary>
	/// <remarks>
	/// The per-bone alignment rotation dictionaries
	/// (<see cref="HereticalSolutions.AnimationRetargeting.Mapping.BoneMappingProfile.SourceAlignmentRotations"/>
	/// /
	/// <see cref="HereticalSolutions.AnimationRetargeting.Mapping.BoneMappingProfile.TargetAlignmentRotations"/>)
	/// are packed as parallel arrays: <see cref="SourceAlignmentKeys"/>[i]
	/// pairs with the quaternion at
	/// <see cref="SourceAlignmentValues"/>[i*4 .. i*4+3] (x, y, z, w),
	/// likewise for the target side. A <c>null</c> dictionary crosses as
	/// <c>null</c> arrays; an empty one as empty arrays.
	/// </remarks>
	[Serializable]
	public sealed class BoneMappingProfileDto
	{
		/// <summary>Display name of the profile.</summary>
		public string Name;

		/// <summary>
		/// Bone-name set hash of the source skeleton, for auto-suggestion.
		/// </summary>
		public string SourceSkeletonFingerprint;

		/// <summary>
		/// Bone-name set hash of the target skeleton, for auto-suggestion.
		/// </summary>
		public string TargetSkeletonFingerprint;

		/// <summary>One mapping entry per source bone.</summary>
		public BoneMappingEntryDto[] Entries;

		/// <summary>Root motion handling settings.</summary>
		public RootMotionSettingsDto RootMotion;

		/// <summary>Hips translation scale (manual value).</summary>
		public float HipTranslationScale;

		/// <summary>
		/// When <c>true</c>, <see cref="HipTranslationScale"/> is a manual
		/// override and the auto ratio is not applied.
		/// </summary>
		public bool OverrideHipScale;

		/// <summary>Multi-bone chain fills (neck fill, arms, legs).</summary>
		public ChainMappingDto[] ChainMappings;

		/// <summary>
		/// Bone ids of the source alignment rotations; index-aligned with
		/// <see cref="SourceAlignmentValues"/>.
		/// </summary>
		public string[] SourceAlignmentKeys;

		/// <summary>
		/// Flat-packed source alignment quaternions (stride 4: x, y, z, w),
		/// index-aligned with <see cref="SourceAlignmentKeys"/>.
		/// </summary>
		public float[] SourceAlignmentValues;

		/// <summary>
		/// Bone ids of the target alignment rotations; index-aligned with
		/// <see cref="TargetAlignmentValues"/>.
		/// </summary>
		public string[] TargetAlignmentKeys;

		/// <summary>
		/// Flat-packed target alignment quaternions (stride 4: x, y, z, w),
		/// index-aligned with <see cref="TargetAlignmentKeys"/>.
		/// </summary>
		public float[] TargetAlignmentValues;
	}
}
