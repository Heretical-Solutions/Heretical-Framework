using System;

namespace HereticalSolutions.AnimationRetargeting.Serialization
{
	/// <summary>
	/// DTO for a
	/// <see cref="HereticalSolutions.AnimationRetargeting.Passes.CurveBuildPassConfig"/>:
	/// the terminal curve-build pass settings. Primitive fields only;
	/// <see cref="FrameRateOverride"/> is <c>null</c> when the source
	/// track's rate is used.
	/// </summary>
	[Serializable]
	public sealed class CurveBuildPassConfigDto
	{
		/// <summary>
		/// Frame rate of the produced clip in frames per second, or
		/// <c>null</c> to use the source track's rate.
		/// </summary>
		public float? FrameRateOverride;

		/// <summary>
		/// Key-reduction tolerance applied per channel (0 = off).
		/// </summary>
		public float ReductionTolerance;

		/// <summary>
		/// Target ids whose channels are IK-critical (they reduce with
		/// <see cref="IkCriticalReductionTolerance"/> instead).
		/// </summary>
		public string[] IkCriticalTargetIds;

		/// <summary>
		/// Reduction tolerance for IK-critical channels (0 = not reduced).
		/// </summary>
		public float IkCriticalReductionTolerance;
	}
}
