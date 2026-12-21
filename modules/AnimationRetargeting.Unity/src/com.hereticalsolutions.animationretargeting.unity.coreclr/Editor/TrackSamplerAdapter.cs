using System;

using HereticalSolutions.Animation.Unity.EditorTools;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.Math.Unity;

using UnityEngine;

namespace HereticalSolutions.AnimationRetargeting.Unity.EditorTools
{
	/// <summary>
	/// Adapts a <see cref="RetargetTrackComponent"/> to the retargeting
	/// core's <see cref="IAnimationSampler"/> (architecture doc §9.1):
	/// samples the track's <see cref="AnimationClip"/> onto the track's
	/// <see cref="GameObject"/> hierarchy, then reads the hierarchy's local
	/// TRS into the target pose via the skeleton's bone-id paths.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The wrapped engine sampler is an <see cref="AnimationModeSampler"/>
	/// when the track's <see cref="RetargetTrackComponent.UseAnimationModeSampler"/>
	/// is set (the default — managed, humanoid-capable, no-residual-scene
	/// guarantees) and a <see cref="PlayableGraphSampler"/> otherwise.
	/// Neither is reimplemented here; humanoid validation happens in the
	/// wrapped sampler's constructor (a humanoid clip without a valid
	/// humanoid avatar on the root throws before any sampling state is
	/// entered).
	/// </para>
	/// <para>
	/// Bone resolution follows the
	/// <see cref="RetargetSkeletonComponent"/> id convention: the
	/// skeleton's root bone id resolves to the sampling root transform
	/// itself, every other bone id is a root-relative path resolved via
	/// <see cref="Transform.Find"/>. The skeleton handed to
	/// <see cref="Sample"/> must have been built with its root at the
	/// track's <see cref="RetargetTrackComponent.SamplingRoot"/> transform.
	/// A bone id that no longer resolves (the hierarchy changed since the
	/// model was built) leaves that bone's current pose value untouched —
	/// mirroring <see cref="SampledTrack.Record"/>'s rest-seeded baseline
	/// for untouched bones.
	/// </para>
	/// <para>
	/// <see cref="Dispose"/> passes through to the wrapped sampler (ending
	/// the owned <see cref="AnimationMode"/> session / destroying the
	/// playable graph); it is idempotent. The scene is never left dirty:
	/// the wrapped samplers restore everything they drove.
	/// </para>
	/// </remarks>
	public sealed class TrackSamplerAdapter : IAnimationSampler
	{
		private readonly RetargetTrackComponent _track;

		private readonly Transform _samplingRoot;

		private readonly AnimationClip _clip;

		private readonly AnimationModeSampler _animationModeSampler;

		private readonly PlayableGraphSampler _playableGraphSampler;

		private bool _disposed;

		/// <summary>
		/// Creates the adapter around the sampler selected by the track's
		/// <see cref="RetargetTrackComponent.UseAnimationModeSampler"/> flag.
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="track"/> is <c>null</c>.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// The track has no clip assigned, or the wrapped sampler's
		/// validation fails (humanoid clip without a valid humanoid avatar;
		/// no <see cref="Animator"/> for the PlayableGraph path).
		/// </exception>
		public TrackSamplerAdapter(RetargetTrackComponent track)
		{
			if (track == null)
			{
				throw new ArgumentNullException(nameof(track));
			}

			AnimationClip clip = track.Clip;

			if (clip == null)
			{
				throw new InvalidOperationException(
					$"Track '{track.name}' has no AnimationClip assigned.");
			}

			GameObject samplingRoot = track.SamplingRoot;

			// The constructors validate the root/clip combination BEFORE
			// any sampling state is entered (humanoid clips require a valid
			// humanoid avatar on the root's Animator).
			if (track.UseAnimationModeSampler)
			{
				_animationModeSampler = new AnimationModeSampler(samplingRoot, clip);
			}
			else
			{
				_playableGraphSampler = new PlayableGraphSampler(samplingRoot, clip);
			}

			_track = track;
			_clip = clip;
			_samplingRoot = samplingRoot.transform;
		}

		/// <summary>The track component being adapted.</summary>
		public RetargetTrackComponent Track
		{
			get => _track;
		}

		/// <summary>Clip duration in seconds.</summary>
		public float Duration
		{
			get => _clip.length;
		}

		/// <summary>Nominal frame rate of the sampled clip.</summary>
		public float FrameRate
		{
			get => _clip.frameRate;
		}

		/// <summary>
		/// Samples the clip at <paramref name="time"/> (seconds) onto the
		/// track's hierarchy, then writes every resolvable bone's local TRS
		/// into <paramref name="target"/>.
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="skeleton"/> or <paramref name="target"/> is
		/// <c>null</c>.
		/// </exception>
		/// <exception cref="ObjectDisposedException">
		/// The adapter was disposed.
		/// </exception>
		public void Sample(float time, SkeletonModel skeleton, PoseState target)
		{
			ThrowIfDisposed();

			if (skeleton == null)
			{
				throw new ArgumentNullException(nameof(skeleton));
			}

			if (target == null)
			{
				throw new ArgumentNullException(nameof(target));
			}

			if (_animationModeSampler != null)
			{
				_animationModeSampler.Sample(time);
			}
			else
			{
				_playableGraphSampler.Sample(time);
			}

			Transform root = _samplingRoot;

			string rootBoneId = skeleton.RootBoneId;

			BoneDefinition[] bones = skeleton.Bones;

			for (int i = 0; i < bones.Length; i++)
			{
				string boneId = bones[i].Id;

				Transform bone = boneId == rootBoneId
					? root
					: root.Find(boneId);

				if (bone == null)
				{
					continue; // Hierarchy changed; leave the baseline value.
				}

				target.SetLocal(
					i,
					new BonePose
					{
						LocalPosition = bone.localPosition.ToNumerics(),
						LocalRotation = bone.localRotation.ToNumerics(),
						LocalScale = bone.localScale.ToNumerics()
					});
			}
		}

		/// <summary>
		/// Disposes the wrapped sampler (ends the owned animation-mode
		/// session / destroys the playable graph). Idempotent.
		/// </summary>
		public void Dispose()
		{
			if (_disposed)
			{
				return;
			}

			_disposed = true;

			_animationModeSampler?.Dispose();
			_playableGraphSampler?.Dispose();
		}

		private void ThrowIfDisposed()
		{
			if (_disposed)
			{
				throw new ObjectDisposedException(nameof(TrackSamplerAdapter));
			}
		}
	}
}
