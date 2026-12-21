namespace HereticalSolutions.AnimationRetargeting.Passes
{
	/// <summary>
	/// Per-run config for <see cref="CurveBuildPass"/> (serializable DTO;
	/// architecture doc §7: every pass carries a config).
	/// </summary>
	public sealed class CurveBuildPassConfig
	{
		/// <summary>
		/// Frame rate of the produced clip in frames per second, or
		/// <c>null</c> (default) to use the source track's rate. Key times
		/// stay on the source track's frame grid; the value is carried as
		/// the clip's nominal rate metadata.
		/// </summary>
		public float? FrameRateOverride;

		/// <summary>
		/// Key-reduction tolerance applied per channel via
		/// <c>CurveOps.Reduce</c> (radians for rotation channels, world
		/// units for position/scale channels). Default 0 — reduction off.
		/// </summary>
		public float ReductionTolerance;

		/// <summary>
		/// Target ids (bone ids) whose channels are IK-critical; their
		/// reduction uses <see cref="IkCriticalReductionTolerance"/> instead
		/// of <see cref="ReductionTolerance"/> (the IK-split tolerance
		/// concept of §7: channels an IK landing feeds are reduced with
		/// their own, typically tighter, budget).
		/// </summary>
		public string[] IkCriticalTargetIds = new string[0];

		/// <summary>
		/// Reduction tolerance for the channels of
		/// <see cref="IkCriticalTargetIds"/>. Default 0 — IK-critical
		/// channels are not reduced.
		/// </summary>
		public float IkCriticalReductionTolerance;
	}
}
