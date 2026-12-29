using System;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Skeleton;

namespace HereticalSolutions.CharacterAnimation.Tests
{
	/// <summary>
	/// A headless <see cref="IAnimationSampler"/> stand-in for the Ozz-backed
	/// skeletal leg: it samples the rest pose (a static clip) and records the
	/// sample calls, so the unified pipeline can be exercised without the ozz
	/// native library.
	/// </summary>
	public sealed class TestClipSampler : IAnimationSampler
	{
		/// <summary>
		/// The number of <see cref="Sample"/> calls so far.
		/// </summary>
		public int SampleCount { get; private set; }

		/// <summary>
		/// The time of the last <see cref="Sample"/> call.
		/// </summary>
		public float LastTime { get; private set; }

		/// <inheritdoc/>
		public float Duration
		{
			get => 1f;
		}

		/// <inheritdoc/>
		public float FrameRate
		{
			get => 30f;
		}

		/// <inheritdoc/>
		public void Sample(float time, SkeletonModel skeleton, PoseState target)
		{
			SampleCount++;

			LastTime = time;

			target.CaptureRestFrom(skeleton);
		}

		/// <inheritdoc/>
		public void Dispose()
		{
		}
	}
}