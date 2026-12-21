namespace HereticalSolutions.AnimationRetargeting.Retargeting
{
	/// <summary>
	/// Per-retarget-run options consumed by the
	/// <c>PoseRetargeter</c>.
	/// </summary>
	/// <remarks>
	/// Root motion is not configured here: the mode
	/// (<see cref="Mapping.ERootMotionMode"/>) and the per-axis scales are
	/// read straight from the profile
	/// (<see cref="Mapping.BoneMappingProfile.RootMotion"/>), so the runtime
	/// behavior always matches the persisted mapping data.
	/// </remarks>
	public sealed class RetargetSettings
	{
		/// <summary>
		/// When <c>true</c> (default), unmapped target bones are pinned to
		/// their rest-pose local transform. When <c>false</c>, their local
		/// pose is left untouched (the frame's baseline value stays), which
		/// allows compositing a retarget over an existing pose.
		/// </summary>
		public bool IncludeUnmappedAsRest = true;

		/// <summary>
		/// Blend weight in [0, 1] with which unmapped
		/// <see cref="Skeleton.BoneRole.Helper"/> bones follow their nearest
		/// mapped ancestor's local rotation delta. Default 0 (off): helper
		/// bones hold the rest pose. Twist roll-off bones are the intended
		/// consumers (the dedicated <c>TwistBoneFollowPass</c> handles them).
		/// </summary>
		public float HelperFollowWeight;

		/// <summary>
		/// Angular tolerance in radians used as the default landing
		/// tolerance by the IK passes (e.g. the chain-fill
		/// rotation-goal landing). Unused by the FK transfer itself.
		/// </summary>
		public float DefaultTolerance = 0.001f;
	}
}
