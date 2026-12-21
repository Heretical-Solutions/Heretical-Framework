namespace HereticalSolutions.AnimationRetargeting.Mapping
{
	/// <summary>
	/// A single source bone → target bone association.
	/// </summary>
	/// <remarks>
	/// One entry exists per source bone of a profile; an entry with
	/// <see cref="TargetBoneId"/> == <c>null</c> and
	/// <see cref="Confidence"/> == <see cref="EMappingConfidence.Unmapped"/>
	/// represents a source bone for which no target could be found.
	/// </remarks>
	public struct BoneMappingEntry
	{
		/// <summary>Stable id of the source bone (<see cref="Skeleton.BoneDefinition.Id"/>).</summary>
		public string SourceBoneId;

		/// <summary>
		/// Stable id of the target bone; <c>null</c> when the source bone is
		/// unmapped.
		/// </summary>
		public string TargetBoneId;

		/// <summary>Confidence of this association.</summary>
		public EMappingConfidence Confidence;

		/// <summary>
		/// Partial blending weight (default 1): at retarget time a weight
		/// below 1 slerps the target local rotation toward its rest pose.
		/// </summary>
		public float Weight;
	}
}
