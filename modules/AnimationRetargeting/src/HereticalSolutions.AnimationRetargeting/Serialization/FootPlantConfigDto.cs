using System;

namespace HereticalSolutions.AnimationRetargeting.Serialization
{
	/// <summary>
	/// DTO for a
	/// <see cref="HereticalSolutions.AnimationRetargeting.Passes.FootPlantConfig"/>:
	/// one foot's plant definition. Primitive fields only;
	/// <see cref="Solver"/> is a string (ordinal, case-sensitive — see
	/// <see cref="ChainMappingDto.Solver"/>); <see cref="PolePosition"/>
	/// is a flat float array (stride 3) or <c>null</c> when unset.
	/// </summary>
	[Serializable]
	public sealed class FootPlantConfigDto
	{
		/// <summary>Label of the foot (metric prefix).</summary>
		public string FootId;

		/// <summary>
		/// Bone id of the foot on the source skeleton; its world track
		/// drives contact detection.
		/// </summary>
		public string SourceFootBoneId;

		/// <summary>
		/// Ordered IK chain bone ids of the leg on the target skeleton,
		/// chain root first, foot last.
		/// </summary>
		public string[] ChainBoneIds;

		/// <summary>IK solver for the leg chain (ordinal, case-sensitive).</summary>
		public string Solver;

		/// <summary>
		/// Optional static world-space pole hint biasing the knee
		/// direction (stride 3: x, y, z); <c>null</c> when unset.
		/// </summary>
		public float[] PolePosition;
	}
}
