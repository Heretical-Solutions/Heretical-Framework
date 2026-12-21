using System;

using HereticalSolutions.AnimationRetargeting.Skeleton;

namespace HereticalSolutions.AnimationRetargeting.Animation
{
	/// <summary>
	/// Engine-side animation playback, sampled deterministically into a pose.
	/// </summary>
	/// <remarks>
	/// This is the seam that keeps the retargeting core engine-free:
	/// recording a <see cref="SampledTrack"/> at a fixed rate through this
	/// interface decouples all downstream math from the engine, so the
	/// retargeting core never calls back into Unity mid-solve. The
	/// implementations (<c>AnimationModeSampler</c>,
	/// <c>PlayableGraphSampler</c>) ship in the Animation family's Unity
	/// editor layer and are consumed here via thin adapters.
	/// </remarks>
	public interface IAnimationSampler : IDisposable
	{
		/// <summary>Clip duration in seconds.</summary>
		float Duration { get; }

		/// <summary>Nominal frame rate of the sampled clip in frames per second.</summary>
		float FrameRate { get; }

		/// <summary>
		/// Writes the pose at time <paramref name="time"/> (seconds) into
		/// <paramref name="target"/> (bones addressed by skeleton indices).
		/// </summary>
		void Sample(float time, SkeletonModel skeleton, PoseState target);
	}
}
