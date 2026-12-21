namespace HereticalSolutions.AnimationRetargeting.Mapping
{
	/// <summary>
	/// How the ground-projected hips (root motion) path is handled by the
	/// retargeting pipeline.
	/// </summary>
	public enum ERootMotionMode
	{
		/// <summary>Keep the root motion on the hips (pass through scaled).</summary>
		Keep,

		/// <summary>
		/// Remove the ground-projected hips motion (in-place loops).
		/// </summary>
		InPlace,

		/// <summary>
		/// Move the ground-projected hips motion onto a dedicated root bone
		/// when the target hierarchy has one.
		/// </summary>
		ExtractToRoot
	}
}
