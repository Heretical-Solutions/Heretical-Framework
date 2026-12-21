using System;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Skeleton;

namespace HereticalSolutions.AnimationRetargeting.Tests.Baking
{
	/// <summary>
	/// Minimal scripted <see cref="IAnimationSampler"/> for the baking
	/// tests: the rest pose everywhere except the root bone, which yaws
	/// by a fixed angle on every frame after the first.
	/// </summary>
	public sealed class ScriptedRootYawSampler : IAnimationSampler
	{
		private readonly string _rootBoneId;

		private readonly float _yawDegrees;

		/// <summary>
		/// Creates the sampler.
		/// </summary>
		/// <param name="rootBoneId">Id of the bone to yaw.</param>
		/// <param name="yawDegrees">
		/// Yaw angle (degrees about +Y) applied on frames after t = 0.
		/// </param>
		/// <param name="duration">Clip duration in seconds.</param>
		/// <param name="frameRate">Nominal frame rate.</param>
		public ScriptedRootYawSampler(
			string rootBoneId,
			float yawDegrees,
			float duration = 1f / 30f,
			float frameRate = 30f)
		{
			_rootBoneId = rootBoneId;
			_yawDegrees = yawDegrees;
			Duration = duration;
			FrameRate = frameRate;
		}

		/// <inheritdoc/>
		public float Duration { get; }

		/// <inheritdoc/>
		public float FrameRate { get; }

		/// <inheritdoc/>
		public void Sample(float time, SkeletonModel skeleton, PoseState target)
		{
			if (time <= 1e-6f)
			{
				return;
			}

			int rootIndex = skeleton.IndexOf(_rootBoneId);

			BonePose pose = target.Local[rootIndex];

			pose.LocalRotation = Retargeting.RetargetTestRigs.RotY(
				_yawDegrees);

			target.SetLocal(rootIndex, pose);
		}

		/// <inheritdoc/>
		public void Dispose()
		{
		}
	}
}
