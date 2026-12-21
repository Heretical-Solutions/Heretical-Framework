namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// The reference pose <see cref="LayerMaskPass"/> blends masked bones
	/// toward (architecture doc §7, order 70).
	/// </summary>
	public enum EReferenceSource
	{
		/// <summary>
		/// The target skeleton's rest-pose local TRS
		/// (<see cref="Skeleton.BoneDefinition.RestLocalPosition"/> /
		/// <see cref="Skeleton.BoneDefinition.RestLocalRotation"/> /
		/// <see cref="Skeleton.BoneDefinition.RestLocalScale"/>).
		/// </summary>
		RestPose,

		/// <summary>
		/// A snapshot of the target pose as it was AT THIS PASS'S ENTRY
		/// this frame (the pass copies the current local pose into a
		/// scratch buffer before blending). Blending the pose toward its
		/// own entry state is an identity operation, so this source is the
		/// explicit no-op reference: it reserves the semantic slot for
		/// pipeline topologies that capture the entry snapshot upstream,
		/// and it can never destroy pose data regardless of configuration.
		/// </summary>
		SourceTrack
	}
}
