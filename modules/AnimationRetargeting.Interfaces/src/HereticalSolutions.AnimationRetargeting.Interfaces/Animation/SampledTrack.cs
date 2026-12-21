using System;

using HereticalSolutions.AnimationRetargeting.Skeleton;

namespace HereticalSolutions.AnimationRetargeting.Animation
{
	/// <summary>
	/// Recorded raw motion: a local <see cref="BonePose"/> per bone per
	/// frame.
	/// </summary>
	/// <remarks>
	/// <see cref="Frames"/> is indexed [frame][bone], bone order matching the
	/// <see cref="SkeletonModel"/> bone order the track was recorded against.
	/// Frame times are uniform: frame <c>i</c> sits at
	/// <c>min(i / FrameRate, Duration)</c> seconds.
	/// </remarks>
	public sealed class SampledTrack
	{
		/// <summary>Frame rate the track was recorded at (frames per second).</summary>
		public float FrameRate;

		/// <summary>Duration of the sampled clip in seconds.</summary>
		public float Duration;

		/// <summary>Local poses per frame per bone: [frame][bone].</summary>
		public BonePose[][] Frames;

		/// <summary>
		/// Samples <paramref name="sampler"/> uniformly over
		/// [0, <see cref="IAnimationSampler.Duration"/>] at
		/// <paramref name="frameRate"/> and returns the recorded track.
		/// </summary>
		/// <remarks>
		/// Frame count is <c>ceil(Duration * frameRate) + 1</c>, so both the
		/// first and the last instant of the clip are captured; the last
		/// frame time is clamped to <see cref="IAnimationSampler.Duration"/>.
		/// Each frame is sampled into a reusable <see cref="PoseState"/>
		/// (seeded with the skeleton's rest pose, so bones the sampler does
		/// not touch hold their rest pose) and deep-copied into
		/// <see cref="Frames"/>.
		/// </remarks>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="sampler"/> or <paramref name="skeleton"/> is
		/// <c>null</c>.
		/// </exception>
		/// <exception cref="ArgumentException">
		/// <paramref name="frameRate"/> is not positive, or the sampler's
		/// duration is negative.
		/// </exception>
		public static SampledTrack Record(
			IAnimationSampler sampler,
			SkeletonModel skeleton,
			float frameRate)
		{
			if (sampler == null)
			{
				throw new ArgumentNullException(nameof(sampler));
			}

			if (skeleton == null)
			{
				throw new ArgumentNullException(nameof(skeleton));
			}

			if (!(frameRate > 0f))
			{
				throw new ArgumentException(
					$"Frame rate must be positive, got {frameRate}.",
					nameof(frameRate));
			}

			float duration = sampler.Duration;

			if (duration < 0f)
			{
				throw new ArgumentException(
					$"Sampler duration must be non-negative, got {duration}.",
					nameof(sampler));
			}

			int boneCount = skeleton.BoneCount;

			int frameCount = (int)MathF.Ceiling(duration * frameRate) + 1;

			var frames = new BonePose[frameCount][];

			var pose = new PoseState(skeleton);

			// Seed with rest: bones the sampler does not write keep their
			// rest pose (mirrors SampledTrackConverter.FromClipData).
			pose.CaptureRestFrom(skeleton);

			for (int f = 0; f < frameCount; f++)
			{
				float time = MathF.Min(f / frameRate, duration);

				sampler.Sample(time, skeleton, pose);

				var frame = new BonePose[boneCount];

				Array.Copy(pose.Local, frame, boneCount);

				frames[f] = frame;
			}

			return new SampledTrack
			{
				FrameRate = frameRate,
				Duration = duration,
				Frames = frames
			};
		}
	}
}
