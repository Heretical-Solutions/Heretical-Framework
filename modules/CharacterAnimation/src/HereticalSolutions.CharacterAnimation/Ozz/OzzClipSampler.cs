using System;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Skeleton;
using HereticalSolutions.Ozz.Runtime;

using OzzC;

namespace HereticalSolutions.CharacterAnimation
{
	/// <summary>
	/// The skeletal playback leg of the unified character pipeline: an
	/// <see cref="IAnimationSampler"/> backed by the ozz-animation runtime
	/// (the <c>ozz_c</c> C API via the <see cref="Ozz"/> module). It samples an
	/// ozz animation at a clip time into bone-local <see cref="BonePose"/>s on
	/// the shared <see cref="SkeletonModel"/>, mapping ozz joint order onto the
	/// skeleton's bone order through an <see cref="OzzSkeletonBridge"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// ozz is time-based (the sampling job takes a 0..1 ratio, not seconds), so
	/// <see cref="Sample"/> converts <c>time / Duration</c> to a ratio and
	/// clamps it to <c>[0, 1]</c>; a host that wants a looping clip wraps the time
	/// before evaluating. <see cref="FrameRate"/> is not an ozz property — it is
	/// the sampling resolution used when a <see cref="SampledTrack"/> is recorded
	/// from this sampler for bake-time constraint passes (default 30).
	/// </para>
	/// <para>
	/// The sampler owns only its sampling context (created in the constructor,
	/// destroyed in <see cref="Dispose"/>); the animation and skeleton handles
	/// are owned by the host and are not destroyed here. The animation's track
	/// count must equal the skeleton's joint count (the animation was baked for
	/// that skeleton); a mismatch is rejected at construction.
	/// </para>
	/// </remarks>
	public sealed class OzzClipSampler : IAnimationSampler
	{
		private const string SamplingContextApi = "ozzc_sampling_context_create";

		private const string SamplingJobApi = "ozzc_sampling_job";

		private readonly OzzAnimationHandle _animation;

		private readonly OzzSkeletonBridge _skeletonBridge;

		private readonly OzzSamplingContextHandle _samplingContext;

		private readonly ozzc_Transform[] _locals;

		private readonly int _jointCount;

		private readonly float _frameRate;

		private bool _disposed;

		/// <summary>
		/// Creates a sampler over an ozz animation and its skeleton bridge.
		/// </summary>
		/// <param name="animation">
		/// The native ozz animation handle (must be valid, and its track count
		/// must equal the bridge's joint count).
		/// </param>
		/// <param name="skeletonBridge">
		/// The bridge mapping the animation's joints onto the shared skeleton.
		/// </param>
		/// <param name="frameRate">
		/// The sampling resolution used when recording a
		/// <see cref="SampledTrack"/> (must be positive). Default 30.
		/// </param>
		/// <exception cref="ArgumentException">
		/// <paramref name="animation"/> is invalid, its track count disagrees
		/// with the bridge's joint count, or <paramref name="frameRate"/> is not
		/// positive.
		/// </exception>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="skeletonBridge"/> is <c>null</c>.
		/// </exception>
		/// <exception cref="OzzException">
		/// The native sampling context could not be created.
		/// </exception>
		public OzzClipSampler(
			OzzAnimationHandle animation,
			OzzSkeletonBridge skeletonBridge,
			float frameRate = 30f)
		{
			if (skeletonBridge == null)
			{
				throw new ArgumentNullException(nameof(skeletonBridge));
			}

			if (!(frameRate > 0f))
			{
				throw new ArgumentException(
					$"Frame rate must be positive, got {frameRate}.",
					nameof(frameRate));
			}

			if (!animation.IsValid)
			{
				throw new ArgumentException(
					"The ozz animation handle is invalid (null).",
					nameof(animation));
			}

			int jointCount = skeletonBridge.JointCount;

			int animationTracks = animation.NumTracks;

			if (animationTracks != jointCount)
			{
				throw new ArgumentException(
					$"The animation has {animationTracks} tracks but the skeleton " +
					$"has {jointCount} joints; the animation was not built for " +
					$"this skeleton.",
					nameof(animation));
			}

			_animation = animation;
			_skeletonBridge = skeletonBridge;
			_frameRate = frameRate;
			_jointCount = jointCount;
			_locals = new ozzc_Transform[jointCount];

			int maxTracks = animationTracks > 8 ? animationTracks : 8;

			IntPtr contextPtr = NativeMethods.ozzc_sampling_context_create(maxTracks);

			if (contextPtr == IntPtr.Zero)
			{
				throw new OzzException(
					ozzc_Result.OZZC_IO_ERROR,
					SamplingContextApi);
			}

			_samplingContext = new OzzSamplingContextHandle(contextPtr);
		}

		/// <inheritdoc/>
		public float Duration
		{
			get => _animation.Duration;
		}

		/// <inheritdoc/>
		public float FrameRate
		{
			get => _frameRate;
		}

		/// <inheritdoc/>
		/// <exception cref="ObjectDisposedException">The sampler is disposed.</exception>
		/// <exception cref="ArgumentException">
		/// <paramref name="skeleton"/> is not the bridge's skeleton.
		/// </exception>
		/// <exception cref="OzzException">The native sampling job failed.</exception>
		public void Sample(float time, SkeletonModel skeleton, PoseState target)
		{
			if (_disposed)
			{
				throw new ObjectDisposedException(nameof(OzzClipSampler));
			}

			if (skeleton == null)
			{
				throw new ArgumentNullException(nameof(skeleton));
			}

			if (target == null)
			{
				throw new ArgumentNullException(nameof(target));
			}

			if (!ReferenceEquals(skeleton, _skeletonBridge.Skeleton))
			{
				throw new ArgumentException(
					"The skeleton is not the bridge's skeleton; the joint-to-bone " +
					"mapping would be invalid.",
					nameof(skeleton));
			}

			float duration = _animation.Duration;

			float ratio = duration > 0f ? time / duration : 0f;

			if (ratio < 0f)
			{
				ratio = 0f;
			}
			else if (ratio > 1f)
			{
				ratio = 1f;
			}

			ozzc_Result result = NativeMethods.ozzc_sampling_job(
				_animation.Ptr,
				ratio,
				_samplingContext.Ptr,
				_locals);

			if (result != ozzc_Result.OZZC_OK)
			{
				throw new OzzException(
					result,
					SamplingJobApi,
					$"ratio {ratio}");
			}

			for (int joint = 0; joint < _jointCount; joint++)
			{
				int boneIndex = _skeletonBridge.ToBoneIndex(joint);

				ozzc_Transform local = _locals[joint];

				target.SetLocal(boneIndex, new BonePose
				{
					LocalPosition = new Vector3(
						local.translation.x,
						local.translation.y,
						local.translation.z),
					LocalRotation = new Quaternion(
						local.rotation.x,
						local.rotation.y,
						local.rotation.z,
						local.rotation.w),
					LocalScale = new Vector3(
						local.scale.x,
						local.scale.y,
						local.scale.z)
				});
			}
		}

		/// <summary>
		/// Destroys the sampler's native sampling context. The animation and
		/// skeleton handles are owned by the host and are not touched.
		/// </summary>
		public void Dispose()
		{
			if (_disposed)
			{
				return;
			}

			_disposed = true;

			_samplingContext.Destroy();
		}
	}
}