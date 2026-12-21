using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;

using HereticalSolutions.AnimationRetargeting.Skeleton;

namespace HereticalSolutions.AnimationRetargeting.Animation
{
	/// <summary>
	/// Conversion between bone-indexed <see cref="SampledTrack"/> frames and
	/// the channel-based <see cref="AnimationClipData"/> of the Animation
	/// family.
	/// </summary>
	/// <remarks>
	/// Channel target ids are bone ids. Every bone produces three channels
	/// (local position → <see cref="Vec3Curve"/>, local rotation →
	/// <see cref="QuatCurve"/>, local scale → <see cref="Vec3Curve"/>), one
	/// key per recorded frame; key reduction is a separate bake-stage step
	/// (<c>CurveOps.Reduce</c>), not done here.
	/// </remarks>
	public static class SampledTrackConverter
	{
		/// <summary>
		/// Converts a recorded track into an animation clip: three channels
		/// per bone (position, rotation, scale), one key per frame at the
		/// track's uniform frame times.
		/// </summary>
		/// <remarks>
		/// Quaternion continuity is enforced per channel via
		/// <see cref="CurveContinuity.EnforceQuaternionNeighborhood"/> after
		/// all keys are added.
		/// </remarks>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="track"/> or <paramref name="skeleton"/> is
		/// <c>null</c>.
		/// </exception>
		/// <exception cref="ArgumentException">
		/// Frame rows of <paramref name="track"/> do not match the
		/// skeleton's bone count.
		/// </exception>
		public static AnimationClipData ToClipData(
			SampledTrack track,
			SkeletonModel skeleton,
			string clipName)
		{
			if (track == null)
			{
				throw new ArgumentNullException(nameof(track));
			}

			if (skeleton == null)
			{
				throw new ArgumentNullException(nameof(skeleton));
			}

			BoneDefinition[] bones = skeleton.Bones;

			int boneCount = bones.Length;

			BonePose[][] frames = track.Frames;

			for (int f = 0; f < frames.Length; f++)
			{
				if (frames[f] == null || frames[f].Length != boneCount)
				{
					throw new ArgumentException(
						$"Frame {f} has {(frames[f] == null ? 0 : frames[f].Length)} " +
						$"bones, expected {boneCount}.",
						nameof(track));
				}
			}

			var channels = new AnimationChannel[boneCount * 3];

			for (int bone = 0; bone < boneCount; bone++)
			{
				string boneId = bones[bone].Id;

				var positionCurve = new Vec3Curve();
				var rotationCurve = new QuatCurve();
				var scaleCurve = new Vec3Curve();

				for (int f = 0; f < frames.Length; f++)
				{
					float time = f / track.FrameRate;

					BonePose pose = frames[f][bone];

					positionCurve.AddKey(Vec3Key.Auto(time, pose.LocalPosition));
					rotationCurve.AddKey(QuatKey.Auto(time, pose.LocalRotation));
					scaleCurve.AddKey(Vec3Key.Auto(time, pose.LocalScale));
				}

				CurveContinuity.EnforceQuaternionNeighborhood(rotationCurve);

				channels[bone * 3] = new AnimationChannel
				{
					Binding = new ChannelBinding(boneId, EChannelProperty.LocalPosition),
					Vec3 = positionCurve
				};

				channels[bone * 3 + 1] = new AnimationChannel
				{
					Binding = new ChannelBinding(boneId, EChannelProperty.LocalRotation),
					Quat = rotationCurve
				};

				channels[bone * 3 + 2] = new AnimationChannel
				{
					Binding = new ChannelBinding(boneId, EChannelProperty.LocalScale),
					Vec3 = scaleCurve
				};
			}

			return new AnimationClipData
			{
				Name = clipName ?? string.Empty,
				FrameRate = track.FrameRate,
				Duration = track.Duration,
				Wrap = ECurveWrap.Clamp,
				Channels = channels,
				Events = new ClipEvent[0]
			};
		}

		/// <summary>
		/// Rebuilds a sampled track from a clip: every channel is evaluated
		/// per frame at <paramref name="frameRate"/> over
		/// [0, <see cref="AnimationClipData.Duration"/>]; bones without a
		/// channel for a property keep their rest pose for that property.
		/// </summary>
		/// <remarks>
		/// Channels whose target id does not identify a bone of
		/// <paramref name="skeleton"/> are skipped. Frame count is
		/// <c>ceil(Duration * frameRate) + 1</c>, matching
		/// <see cref="SampledTrack.Record"/>.
		/// </remarks>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="clip"/> or <paramref name="skeleton"/> is
		/// <c>null</c>.
		/// </exception>
		/// <exception cref="ArgumentException">
		/// <paramref name="frameRate"/> is not positive.
		/// </exception>
		public static SampledTrack FromClipData(
			AnimationClipData clip,
			SkeletonModel skeleton,
			float frameRate)
		{
			if (clip == null)
			{
				throw new ArgumentNullException(nameof(clip));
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

			float duration = clip.Duration;

			int frameCount = (int)MathF.Ceiling(duration * frameRate) + 1;

			BoneDefinition[] bones = skeleton.Bones;

			int boneCount = bones.Length;

			var frames = new BonePose[frameCount][];

			for (int f = 0; f < frameCount; f++)
			{
				var frame = new BonePose[boneCount];

				for (int bone = 0; bone < boneCount; bone++)
				{
					// Rest pose is the baseline: bones (or properties)
					// without channels keep it.
					frame[bone] = new BonePose
					{
						LocalPosition = bones[bone].RestLocalPosition,
						LocalRotation = bones[bone].RestLocalRotation,
						LocalScale = bones[bone].RestLocalScale
					};
				}

				frames[f] = frame;
			}

			AnimationChannel[] clipChannels = clip.Channels ?? new AnimationChannel[0];

			var channelsByBone = new List<AnimationChannel>[boneCount];

			for (int c = 0; c < clipChannels.Length; c++)
			{
				AnimationChannel channel = clipChannels[c];

				if (channel == null || !channel.Enabled)
				{
					continue;
				}

				int bone = skeleton.IndexOf(channel.Binding.TargetId);

				if (bone < 0)
				{
					// Unknown target id: not a bone of this skeleton.
					continue;
				}

				(channelsByBone[bone] ??= new List<AnimationChannel>()).Add(channel);
			}

			for (int bone = 0; bone < boneCount; bone++)
			{
				List<AnimationChannel> boneChannels = channelsByBone[bone];

				if (boneChannels == null)
				{
					continue;
				}

				for (int c = 0; c < boneChannels.Count; c++)
				{
					AnimationChannel channel = boneChannels[c];

					for (int f = 0; f < frameCount; f++)
					{
						float time = MathF.Min(f / frameRate, duration);

						BonePose pose = frames[f][bone];

						switch (channel.Binding.Property)
						{
							case EChannelProperty.LocalPosition:

								if (channel.Vec3 != null)
								{
									pose.LocalPosition = CurveEvaluator.Evaluate(
										channel.Vec3, time);
								}

								break;

							case EChannelProperty.LocalRotation:

								if (channel.Quat != null)
								{
									pose.LocalRotation = CurveEvaluator.Evaluate(
										channel.Quat, time);
								}

								break;

							case EChannelProperty.LocalScale:

								if (channel.Vec3 != null)
								{
									pose.LocalScale = CurveEvaluator.Evaluate(
										channel.Vec3, time);
								}

								break;

							default:

								// Custom properties do not map to bone TRS.
								break;
						}

						frames[f][bone] = pose;
					}
				}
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
