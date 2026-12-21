using System;
using System.Numerics;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;

using HereticalSolutions.AnimationRetargeting.Skeleton;

namespace HereticalSolutions.AnimationRetargeting.Layers
{
	/// <summary>
	/// Data-level trajectory edit operations on baked
	/// <see cref="AnimationClipData"/> clips — the operations the scene-view
	/// handles drive (ARCHITECTURE §10). All ops mutate the clip in place,
	/// enforce quaternion hemisphere continuity afterwards, and invalidate
	/// previously held key indices (structural ops may re-sort).
	/// </summary>
	/// <remarks>
	/// Operations that need parent-frame context (translate in world space)
	/// evaluate the whole clip per touched key via FK — O(keys × channels)
	/// per call. That is acceptable for editor interactivity; batch edits
	/// over many keys should prefer curve-level ops.
	/// </remarks>
	public static class TrajectoryEditOps
	{
		/// <summary>
		/// Shifts the bone's position channel by a world-space delta over
		/// [t0, t1]. The delta is converted into the parent bone's local
		/// frame per key (the parent's world rotation is evaluated from the
		/// clip at the key time). If the bone has no position channel, one is
		/// created, seeded from the skeleton's rest local position.
		/// </summary>
		public static void TranslateBoneTrajectory(
			AnimationClipData clip,
			SkeletonModel skeleton,
			string boneId,
			Vector3 worldDelta,
			float t0,
			float t1)
		{
			if (clip == null)
			{
				throw new ArgumentNullException(nameof(clip));
			}

			if (skeleton == null)
			{
				throw new ArgumentNullException(nameof(skeleton));
			}

			int boneIndex = skeleton.IndexOf(boneId);

			if (boneIndex < 0)
			{
				throw new ArgumentException(
					$"Unknown bone id '{boneId}'.",
					nameof(boneId));
			}

			AnimationChannel channel = FindOrCreateChannel(
				clip, boneId, EChannelProperty.LocalPosition);

			if (channel.Vec3 == null)
			{
				channel.Vec3 = new Vec3Curve();

				channel.Vec3.AddKey(Vec3Key.Auto(
					0f,
					skeleton.Bones[boneIndex].RestLocalPosition));
			}

			Vec3Curve position = channel.Vec3;

			int parentIndex = skeleton.Bones[boneIndex].ParentIndex;

			// Snapshot key count/times first: SetKey does not re-sort when
			// the time is unchanged, but values feed the tangent re-solve.
			int keyCount = position.KeyCount;

			var pose = new PoseState(skeleton);

			pose.CaptureRestFrom(skeleton);

			for (int k = 0; k < keyCount; k++)
			{
				Vec3Key key = position.GetKey(k);

				if (key.Time < t0 || key.Time > t1)
				{
					continue;
				}

				Quaternion parentWorldRotation = Quaternion.Identity;

				if (parentIndex >= 0)
				{
					EvaluateClipPose(clip, skeleton, key.Time, pose);

					pose.EvaluateWorld();

					parentWorldRotation = pose.WorldRotations[parentIndex];
				}

				Vector3 localDelta = Vector3.Transform(
					worldDelta,
					Quaternion.Inverse(parentWorldRotation));

				key.Value += localDelta;

				position.SetKey(k, key);
			}
		}

		/// <summary>
		/// Scales the bone's rotation swing over [t0, t1] about the pose at
		/// <paramref name="t0"/> — "wider/shorter swings". Per key:
		/// deviation = key · refRot⁻¹ (right-invariant delta from the
		/// reference), scaled = Slerp(identity, deviation, angleScale) ·
		/// refRot. <paramref name="angleScale"/> 2 doubles the deviation
		/// angle from the reference pose; 0 collapses to the reference;
		/// negative values mirror the swing through the reference
		/// (documented, rarely useful).
		/// </summary>
		public static void ScaleBoneSwing(
			AnimationClipData clip,
			SkeletonModel skeleton,
			string boneId,
			float angleScale,
			float t0,
			float t1)
		{
			if (clip == null)
			{
				throw new ArgumentNullException(nameof(clip));
			}

			if (skeleton == null)
			{
				throw new ArgumentNullException(nameof(skeleton));
			}

			if (skeleton.IndexOf(boneId) < 0)
			{
				throw new ArgumentException(
					$"Unknown bone id '{boneId}'.",
					nameof(boneId));
			}

			AnimationChannel channel = FindChannel(
				clip, boneId, EChannelProperty.LocalRotation);

			if (channel.Quat == null)
			{
				return;
			}

			QuatCurve rotation = channel.Quat;

			Quaternion referenceRotation =
				CurveEvaluator.Evaluate(rotation, t0);

			Quaternion inverseReference =
				Quaternion.Inverse(referenceRotation);

			int keyCount = rotation.KeyCount;

			for (int k = 0; k < keyCount; k++)
			{
				QuatKey key = rotation.GetKey(k);

				if (key.Time < t0 || key.Time > t1)
				{
					continue;
				}

				Quaternion deviation = Quaternion.Normalize(
					key.Value * inverseReference);

				Quaternion scaled = Quaternion.Normalize(
					Quaternion.Slerp(
						Quaternion.Identity,
						deviation,
						angleScale)
					* referenceRotation);

				key.Value = scaled;

				rotation.SetKey(k, key);
			}

			CurveContinuity.EnforceQuaternionNeighborhood(rotation);
		}

		/// <summary>
		/// Warps the timing of every channel of the bone: keys inside
		/// [t0, t1] are remapped linearly into [newT0, newT1] (delegates to
		/// <see cref="CurveOps.WarpRange(QuatCurve, float, float, float, float)"/>
		/// per channel).
		/// </summary>
		/// <remarks>
		/// Keys after t1 shift by (newT1 − t1) — so the clip's
		/// <see cref="AnimationClipData.Duration"/> is extended by the same
		/// amount to keep warped content inside the clip's playable range
		/// (samplers clamp/wrap at Duration).
		/// </remarks>
		public static void WarpBoneTiming(
			AnimationClipData clip,
			string boneId,
			float t0,
			float t1,
			float newT0,
			float newT1)
		{
			if (clip == null)
			{
				throw new ArgumentNullException(nameof(clip));
			}

			clip.Duration += newT1 - t1;

			// Baked clips use split per-property channels: warp every channel
			// whose target is this bone.
			for (int i = 0; i < clip.Channels.Length; i++)
			{
				AnimationChannel channel = clip.Channels[i];

				if (channel == null
					|| channel.Binding.TargetId != boneId)
				{
					continue;
				}

				if (channel.Vec3 != null)
				{
					CurveOps.WarpRange(channel.Vec3, t0, t1, newT0, newT1);
				}

				if (channel.Quat != null)
				{
					CurveOps.WarpRange(channel.Quat, t0, t1, newT0, newT1);

					CurveContinuity.EnforceQuaternionNeighborhood(channel.Quat);
				}

				if (channel.Float != null)
				{
					CurveOps.WarpRange(channel.Float, t0, t1, newT0, newT1);
				}
			}
		}

		/// <summary>
		/// Finds the channel for (boneId, property). Note that baked clips
		/// use SPLIT per-property channels (one AnimationChannel per
		/// bone × property pair), so matching on bone id alone is wrong.
		/// </summary>
		private static AnimationChannel FindChannel(
			AnimationClipData clip,
			string boneId,
			EChannelProperty property)
		{
			for (int i = 0; i < clip.Channels.Length; i++)
			{
				AnimationChannel channel = clip.Channels[i];

				if (channel != null
					&& channel.Binding.TargetId == boneId
					&& channel.Binding.Property == property)
				{
					return channel;
				}
			}

			return null;
		}

		private static AnimationChannel FindOrCreateChannel(
			AnimationClipData clip,
			string boneId,
			EChannelProperty property)
		{
			AnimationChannel channel = FindChannel(clip, boneId, property);

			if (channel != null)
			{
				return channel;
			}

			channel = new AnimationChannel
			{
				Binding = new ChannelBinding
				{
					TargetId = boneId,
					Property = property,
					CustomProperty = null,
				},
				Enabled = true,
			};

			int oldLength = clip.Channels.Length;

			Array.Resize(ref clip.Channels, oldLength + 1);

			clip.Channels[oldLength] = channel;

			return channel;
		}

		/// <summary>
		/// Evaluates the clip into <paramref name="pose"/> at
		/// <paramref name="time"/>: channels overwrite their bones' locals;
		/// channel-less bones keep rest. Callers must invoke
		/// <see cref="PoseState.EvaluateWorld"/> afterwards.
		/// </summary>
		private static void EvaluateClipPose(
			AnimationClipData clip,
			SkeletonModel skeleton,
			float time,
			PoseState pose)
		{
			pose.CaptureRestFrom(skeleton);

			for (int i = 0; i < clip.Channels.Length; i++)
			{
				AnimationChannel channel = clip.Channels[i];

				if (channel == null || !channel.Enabled)
				{
					continue;
				}

				int boneIndex = skeleton.IndexOf(channel.Binding.TargetId);

				if (boneIndex < 0)
				{
					continue;
				}

				BonePose bonePose = pose.Local[boneIndex];

				switch (channel.Binding.Property)
				{
					case EChannelProperty.LocalPosition:

						if (channel.Vec3 != null)
						{
							bonePose.LocalPosition = CurveEvaluator.Evaluate(
								channel.Vec3, time);
						}

						break;

					case EChannelProperty.LocalRotation:

						if (channel.Quat != null)
						{
							bonePose.LocalRotation = CurveEvaluator.Evaluate(
								channel.Quat, time);
						}

						break;

					case EChannelProperty.LocalScale:

						if (channel.Vec3 != null)
						{
							bonePose.LocalScale = CurveEvaluator.Evaluate(
								channel.Vec3, time);
						}

						break;
				}

				pose.SetLocal(boneIndex, bonePose);
			}
		}
	}
}
