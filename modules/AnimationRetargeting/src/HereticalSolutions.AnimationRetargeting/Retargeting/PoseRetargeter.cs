using System;
using System.Numerics;

using HereticalSolutions.Animation.Clips;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.Math;

namespace HereticalSolutions.AnimationRetargeting.Retargeting
{
	/// <summary>
	/// The core FK retargeter: transfers one source pose onto the target
	/// skeleton per frame (rest-delta rotation transfer + hips translation
	/// scaling), or a whole <see cref="SampledTrack"/> into an
	/// <see cref="AnimationClipData"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Rotation transfer (§6.1 of the architecture doc): per mapped bone
	/// pair (s→t), per frame, with both rest and current rotations in world
	/// space:
	/// <code>
	/// D              = R_source_world * inverse(R_source_rest_world)
	/// R_target_world = D * R_target_rest_world
	/// R_target_local = inverse(R_target_parent_world) * R_target_world
	/// </code>
	/// The pass is single and parent-ordered: the target skeleton is
	/// topologically sorted, so a parent's world rotation is already solved
	/// when its children compute.
	/// </para>
	/// <para>
	/// Alignment rotations (bone-direction convention mismatch, §6.1):
	/// when the profile carries alignment rotations for the pair
	/// (<see cref="BoneMappingProfile.SourceAlignmentRotations"/> keyed by
	/// source bone id, <see cref="BoneMappingProfile.TargetAlignmentRotations"/>
	/// keyed by target bone id), the delta is conjugated into the aligned
	/// frame and re-based onto the aligned target rest. With A_s / A_t the
	/// pair's alignment rotations, the composition is
	/// <code>
	/// D'             = A_s * D * inverse(A_s)
	/// R_target_world = D' * A_t * R_target_rest_world * inverse(A_t)
	/// </code>
	/// Both sides use the same conjugation idiom (the composition is
	/// symmetric); a missing entry counts as identity, so a profile without
	/// calibration data reduces to the plain delta formula.
	/// </para>
	/// <para>
	/// Hips translation (§6.3): only the target bone whose id equals
	/// <see cref="SkeletonModel.HipsBoneId"/> receives translation;
	/// <code>
	/// hipsWorldTarget = hipsRestWorldTarget
	///                 + (hipsWorldSource - hipsRestWorldSource) * scale
	/// </code>
	/// where <c>scale</c> is
	/// <see cref="BoneMappingProfile.HipTranslationScale"/> when
	/// <see cref="BoneMappingProfile.OverrideHipScale"/> is set, otherwise
	/// <c>targetHipsRestHeight / sourceHipsRestHeight</c> (guarded: a
	/// degenerate source hips height falls back to 1). The horizontal (XZ)
	/// components are additionally multiplied by
	/// <see cref="RootMotionSettings.HorizontalScale"/>, the vertical (Y)
	/// component by <see cref="RootMotionSettings.VerticalScale"/>.
	/// </para>
	/// <para>
	/// Root motion modes (<see cref="RootMotionSettings.Mode"/>):
	/// <see cref="ERootMotionMode.Keep"/> leaves the full scaled delta on
	/// the hips; <see cref="ERootMotionMode.InPlace"/> removes the
	/// ground-projected (scaled, per-axis-weighted XZ) delta from the hips;
		/// <see cref="ERootMotionMode.ExtractToRoot"/> moves that
		/// ground-projected delta onto the root bone's local translation
		/// while the hips keep the full scaled delta in world space: the
		/// world-space result is identical to Keep, the ground motion is
		/// carried by the root's channel, and the hips' local translation
		/// (expressed in the moved parent frame) contains only the vertical
		/// part. When the root <em>is</em> the hips, the modes coincide and
		/// the mode behaves exactly as Keep. The delta is expressed in the
		/// root's local space via the root parent's world rotation
		/// (identity for a parentless root).
		/// </para>
	/// <para>
	/// All other bones are rotations-only: position and scale stay at their
	/// rest values (bone lengths differ between rigs — raw translation
	/// transfer would distort the pose).
	/// </para>
	/// <para>
	/// Unmapped target bones: pinned to rest when
	/// <see cref="RetargetSettings.IncludeUnmappedAsRest"/> is set;
	/// <see cref="BoneRole.Helper"/> bones additionally follow their nearest
	/// mapped ancestor's local rotation delta, slerp-split by
	/// <see cref="RetargetSettings.HelperFollowWeight"/>, when that weight
	/// is positive. When the setting is off, unmapped bones keep whatever
	/// local pose the frame started with (baseline compositing).
	/// </para>
	/// <para>
	/// <see cref="BoneDefinition.RetargetEnabled"/> is honored as a
	/// per-bone kill switch on the target side: a disabled target bone
	/// takes the unmapped path even when a mapping entry exists.
	/// </para>
	/// <para>
	/// Chain fills (<see cref="BoneMappingProfile.ChainMappings"/>) are a pass-pipeline concern (<c>ChainFillPass</c>); their presence in a profile
	/// is ignored here, not an error. No IK solver is invoked by this
	/// class.
	/// </para>
	/// <para>
	/// The retargeter is stateless; all per-run state lives on the
	/// <see cref="RetargetContext"/>. Not thread-safe across a shared
	/// context (the scratch arrays are reused); one context per concurrent
	/// bake.
	/// </para>
	/// </remarks>
	public sealed class PoseRetargeter
	{
		/// <summary>
		/// Transfers one frame: the source pose currently held by
		/// <see cref="RetargetContext.SourcePose"/> is retargeted into
		/// <see cref="RetargetContext.TargetPose"/>.
		/// </summary>
		/// <remarks>
		/// The solved world transforms are left in the context's scratch
		/// arrays (<see cref="RetargetContext.TargetWorldPositions"/> /
		/// <see cref="RetargetContext.TargetWorldRotations"/>). The target
		/// pose itself stays dirty — no <c>EvaluateWorld</c> is forced —
		/// so track baking can read the locals without paying for an FK
		/// pass; the scratch arrays carry the world data.
		/// </remarks>
		/// <param name="ctx">The prepared retarget context.</param>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="ctx"/> is <c>null</c>.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// The context is invalid (unassigned fields, pose/skeleton bone
		/// count mismatch).
		/// </exception>
		public void RetargetFrame(RetargetContext ctx)
		{
			if (ctx == null)
			{
				throw new ArgumentNullException(nameof(ctx));
			}

			if (!ctx.IsPrepared)
			{
				ctx.Prepare();
			}

			ctx.SourcePose.EvaluateWorld();

			SkeletonModel source = ctx.Source;
			SkeletonModel target = ctx.Target;

			PoseState sourcePose = ctx.SourcePose;
			PoseState targetPose = ctx.TargetPose;

			BoneMappingProfile profile = ctx.Mapping;
			RetargetSettings settings = ctx.Settings;

			BoneDefinition[] sourceBones = source.Bones;
			BoneDefinition[] targetBones = target.Bones;

			BoneMappingEntry[] entries = profile.Entries;

			int[] mappingEntryByTargetBone = ctx.MappingEntryByTargetBone;
			int[] sourceBoneByTargetBone = ctx.SourceBoneByTargetBone;

			Quaternion[] targetWorldRotations = ctx.TargetWorldRotations;
			Vector3[] targetWorldPositions = ctx.TargetWorldPositions;

			float helperFollowWeight =
				NumericsHelpers.Clamp01(settings.HelperFollowWeight);

			for (int i = 0; i < targetBones.Length; i++)
			{
				BoneDefinition targetBone = targetBones[i];

				int parentIndex = targetBone.ParentIndex;

				Quaternion parentWorldRotation = parentIndex >= 0
					? targetWorldRotations[parentIndex]
					: Quaternion.Identity;

				BonePose result = new BonePose
				{
					LocalPosition = targetBone.RestLocalPosition,
					LocalRotation = targetBone.RestLocalRotation,
					LocalScale = targetBone.RestLocalScale
				};

				int entryIndex = targetBone.RetargetEnabled
					? mappingEntryByTargetBone[i]
					: -1;

				int sourceIndex = entryIndex >= 0
					? sourceBoneByTargetBone[i]
					: -1;

				if (sourceIndex >= 0)
				{
					// Mapped bone: rest-delta rotation transfer (§6.1),
					// optionally conjugated through the alignment frames.

					BoneDefinition sourceBone = sourceBones[sourceIndex];

					Quaternion sourceWorldRotation =
						sourcePose.WorldRotations[sourceIndex];

					Quaternion delta = Quaternion.Normalize(
						sourceWorldRotation
						* Quaternion.Inverse(
							source.RestWorldRotations[sourceIndex]));

					Quaternion targetWorldRotation;

					bool hasSourceAlignment =
						profile.SourceAlignmentRotations.TryGetValue(
							sourceBone.Id, out Quaternion sourceAlignment);

					bool hasTargetAlignment =
						profile.TargetAlignmentRotations.TryGetValue(
							targetBone.Id, out Quaternion targetAlignment);

					if (hasSourceAlignment || hasTargetAlignment)
					{
						if (!hasSourceAlignment)
						{
							sourceAlignment = Quaternion.Identity;
						}

						if (!hasTargetAlignment)
						{
							targetAlignment = Quaternion.Identity;
						}

						// D' = A_s * D * inverse(A_s)
						Quaternion alignedDelta = Quaternion.Normalize(
							sourceAlignment
							* delta
							* Quaternion.Inverse(sourceAlignment));

						// R_t_world = D' * A_t * R_t_rest * inverse(A_t)
						targetWorldRotation = Quaternion.Normalize(
							alignedDelta
							* targetAlignment
							* target.RestWorldRotations[i]
							* Quaternion.Inverse(targetAlignment));
					}
					else
					{
						targetWorldRotation = Quaternion.Normalize(
							delta * target.RestWorldRotations[i]);
					}

					Quaternion targetLocalRotation = Quaternion.Normalize(
						Quaternion.Inverse(parentWorldRotation)
						* targetWorldRotation);

					float weight =
						NumericsHelpers.Clamp01(entries[entryIndex].Weight);

					if (weight < 1f)
					{
						targetLocalRotation = Quaternion.Normalize(
							Quaternion.Slerp(
								targetLocalRotation,
								targetBone.RestLocalRotation,
								1f - weight));
					}

					result.LocalRotation = targetLocalRotation;

					targetWorldRotations[i] = Quaternion.Normalize(
						parentWorldRotation * targetLocalRotation);
				}
				else
				{
					// Unmapped bone: rest pose (when enabled); helper bones
					// may follow their nearest mapped ancestor's local
					// delta, slerp-split by HelperFollowWeight.

					if (!settings.IncludeUnmappedAsRest)
					{
						result = targetPose.Local[i];
					}
					else if (helperFollowWeight > 0f
						&& targetBone.Role == BoneRole.Helper)
					{
						Quaternion ancestorLocalDelta =
							FindNearestMappedAncestorLocalDelta(
								ctx,
								i,
								sourceBones,
								sourcePose,
								entries,
								mappingEntryByTargetBone,
								sourceBoneByTargetBone);

						result.LocalRotation = Quaternion.Normalize(
							Quaternion.Slerp(
								targetBone.RestLocalRotation,
								Quaternion.Normalize(
									ancestorLocalDelta
									* targetBone.RestLocalRotation),
								helperFollowWeight));
					}

					targetWorldRotations[i] = Quaternion.Normalize(
						parentWorldRotation * result.LocalRotation);
				}

				targetWorldPositions[i] = parentIndex >= 0
					? targetWorldPositions[parentIndex]
						+ Vector3.Transform(
							result.LocalPosition,
							parentWorldRotation)
					: result.LocalPosition;

				targetPose.SetLocal(i, result);
			}

			ApplyHipsTranslation(
				ctx,
				sourcePose,
				targetPose,
				targetBones,
				targetWorldRotations,
				targetWorldPositions);
		}

		/// <summary>
		/// Retargets a whole sampled track into an
		/// <see cref="AnimationClipData"/>: per frame, the source frame pose
		/// is pushed into <see cref="RetargetContext.SourcePose"/>,
		/// <see cref="RetargetFrame"/> runs, and the solved target locals
		/// are recorded.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The solved frames are assembled into a <see cref="SampledTrack"/>
		/// (same frame rate, duration and frame count as the source track)
		/// and converted through
		/// <see cref="SampledTrackConverter.ToClipData"/>: the simplest
		/// correct path — the converter owns the channel layout (three
		/// channels per bone, keyed by bone id), key timing, and quaternion
		/// neighborhood continuity.
		/// </para>
		/// <para>
		/// Frame rows of <paramref name="track"/> must match the source
		/// skeleton's bone count (as produced by
		/// <see cref="SampledTrack.Record"/>).
		/// </para>
		/// <para>
		/// This method performs FK transfer only; the pass pipeline
		/// (<c>IPass</c>, chain fills, IK landings, curve reduction)
		/// applies corrections around it. Chain mappings present on the profile are
		/// inert here.
		/// </para>
		/// </remarks>
		/// <param name="track">The sampled source track.</param>
		/// <param name="ctx">The retarget context.</param>
		/// <param name="clipName">
		/// Name for the produced clip (<c>null</c> → empty).
		/// </param>
		/// <returns>The retargeted clip.</returns>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="track"/> or <paramref name="ctx"/> is
		/// <c>null</c>.
		/// </exception>
		/// <exception cref="ArgumentException">
		/// A frame row of <paramref name="track"/> does not match the
		/// source skeleton's bone count.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// The context is invalid (unassigned fields, pose/skeleton bone
		/// count mismatch).
		/// </exception>
		public AnimationClipData RetargetTrack(
			SampledTrack track,
			RetargetContext ctx,
			string clipName = null)
		{
			if (track == null)
			{
				throw new ArgumentNullException(nameof(track));
			}

			if (ctx == null)
			{
				throw new ArgumentNullException(nameof(ctx));
			}

			if (!ctx.IsPrepared)
			{
				ctx.Prepare();
			}

			BonePose[][] frames = track.Frames;

			int sourceBoneCount = ctx.Source.BoneCount;
			int targetBoneCount = ctx.Target.BoneCount;

			var solvedFrames = new BonePose[frames.Length][];

			for (int f = 0; f < frames.Length; f++)
			{
				BonePose[] sourceFrame = frames[f];

				if (sourceFrame == null || sourceFrame.Length != sourceBoneCount)
				{
					throw new ArgumentException(
						$"Frame {f} has " +
						$"{(sourceFrame == null ? 0 : sourceFrame.Length)} " +
						$"bones, expected {sourceBoneCount} (source skeleton).",
						nameof(track));
				}

				for (int bone = 0; bone < sourceBoneCount; bone++)
				{
					ctx.SourcePose.SetLocal(bone, sourceFrame[bone]);
				}

				RetargetFrame(ctx);

				var solvedFrame = new BonePose[targetBoneCount];

				Array.Copy(ctx.TargetPose.Local, solvedFrame, targetBoneCount);

				solvedFrames[f] = solvedFrame;
			}

			var solvedTrack = new SampledTrack
			{
				FrameRate = track.FrameRate,
				Duration = track.Duration,
				Frames = solvedFrames
			};

			return SampledTrackConverter.ToClipData(
				solvedTrack,
				ctx.Target,
				clipName);
		}

		// Computes the hips translation per §6.3 and applies the root
		// motion mode (Keep / InPlace / ExtractToRoot). Runs after the
		// rotation pass so the hips' parent world rotation is final when
		// the world-space hips position is converted back to local space.
		private static void ApplyHipsTranslation(
			RetargetContext ctx,
			PoseState sourcePose,
			PoseState targetPose,
			BoneDefinition[] targetBones,
			Quaternion[] targetWorldRotations,
			Vector3[] targetWorldPositions)
		{
			string hipsBoneId = ctx.Target.HipsBoneId;

			if (hipsBoneId == null)
			{
				return;
			}

			int hipsTargetIndex = ctx.Target.IndexOf(hipsBoneId);

			if (hipsTargetIndex < 0)
			{
				return;
			}

			string sourceHipsBoneId = ctx.Source.HipsBoneId;

			if (sourceHipsBoneId == null)
			{
				return;
			}

			int hipsSourceIndex = ctx.Source.IndexOf(sourceHipsBoneId);

			if (hipsSourceIndex < 0)
			{
				return;
			}

			BoneMappingProfile profile = ctx.Mapping;

			RootMotionSettings rootMotion = profile.RootMotion;

			float scale;

			if (profile.OverrideHipScale)
			{
				scale = profile.HipTranslationScale;
			}
			else
			{
				float sourceHipsRestHeight = ctx.Source.HipsRestHeight;

				scale = sourceHipsRestHeight > NumericsHelpers.EPSILON
					? ctx.Target.HipsRestHeight / sourceHipsRestHeight
					: 1f;
			}

			// World-space hips delta from the source's rest.
			Vector3 sourceDelta =
				sourcePose.WorldPositions[hipsSourceIndex]
				- ctx.Source.RestWorldPositions[hipsSourceIndex];

			// Proportion scale, then the per-axis split: horizontal (XZ)
			// by HorizontalScale, vertical (Y) by VerticalScale.
			Vector3 scaledDelta = new Vector3(
				sourceDelta.X * scale * rootMotion.HorizontalScale,
				sourceDelta.Y * scale * rootMotion.VerticalScale,
				sourceDelta.Z * scale * rootMotion.HorizontalScale);

			Vector3 groundDelta = new Vector3(scaledDelta.X, 0f, scaledDelta.Z);

			Vector3 hipsDelta = scaledDelta;

			bool extractToRoot =
				rootMotion.Mode == ERootMotionMode.ExtractToRoot;

			if (rootMotion.Mode == ERootMotionMode.InPlace)
			{
				// The ground-projected delta leaves the hips entirely.
				hipsDelta -= groundDelta;
			}
			else if (extractToRoot)
			{
				// The root picks up the ground-projected delta (world-space
				// result unchanged: the hips keep the full scaled delta and
				// inherit the ground motion through the moved root).
				AddGroundDeltaToRoot(
					ctx,
					targetPose,
					targetBones,
					targetWorldRotations,
					targetWorldPositions,
					groundDelta);
			}

			// hipsWorldTarget = hipsRestWorldTarget + delta, converted back
			// to local space through the (already solved) parent world
			// frame. Under ExtractToRoot the parent frame already moved by
			// the ground delta, so the hips' local translation contains
			// only the vertical part.
			Vector3 hipsWorldTarget =
				ctx.Target.RestWorldPositions[hipsTargetIndex] + hipsDelta;

			BoneDefinition hipsBone = targetBones[hipsTargetIndex];

			int hipsParentIndex = hipsBone.ParentIndex;

			Vector3 hipsLocalPosition;

			if (hipsParentIndex >= 0)
			{
				hipsLocalPosition = Vector3.Transform(
					hipsWorldTarget - targetWorldPositions[hipsParentIndex],
					Quaternion.Inverse(targetWorldRotations[hipsParentIndex]));
			}
			else
			{
				hipsLocalPosition = hipsWorldTarget;
			}

			BonePose hipsPose = targetPose.Local[hipsTargetIndex];

			hipsPose.LocalPosition = hipsLocalPosition;

			targetPose.SetLocal(hipsTargetIndex, hipsPose);

			targetWorldPositions[hipsTargetIndex] = hipsWorldTarget;

			if (extractToRoot)
			{
				// Refresh the subtree below the hips so the published
				// scratch worlds reflect the final hips frame (the
				// rotation pass ran before the hips translation).
				RefreshSubtreeWorlds(
					ctx,
					targetPose,
					targetBones,
					targetWorldRotations,
					targetWorldPositions,
					hipsTargetIndex);
			}
		}

		// ExtractToRoot: adds the ground-projected delta to the root bone's
		// local translation (expressed in the root's local space through
		// its parent's world rotation — identity for a parentless root)
		// and refreshes the subtree worlds below it so the caller's hips
		// local conversion sees the moved parent frame. When the root IS
		// the hips, the rotation pass already placed the delta on it and
		// the hips write below is a no-op — the mode behaves as Keep.
		private static void AddGroundDeltaToRoot(
			RetargetContext ctx,
			PoseState targetPose,
			BoneDefinition[] targetBones,
			Quaternion[] targetWorldRotations,
			Vector3[] targetWorldPositions,
			Vector3 groundDelta)
		{
			int rootIndex = ctx.Target.IndexOf(ctx.Target.RootBoneId);

			if (rootIndex < 0)
			{
				return;
			}

			int rootParentIndex = targetBones[rootIndex].ParentIndex;

			Quaternion rootParentWorldRotation = rootParentIndex >= 0
				? targetWorldRotations[rootParentIndex]
				: Quaternion.Identity;

			Vector3 rootParentWorldPosition = rootParentIndex >= 0
				? targetWorldPositions[rootParentIndex]
				: Vector3.Zero;

			// World-space delta → root-local delta.
			Vector3 localDelta = Vector3.Transform(
				groundDelta,
				Quaternion.Inverse(rootParentWorldRotation));

			BonePose rootPose = targetPose.Local[rootIndex];

			rootPose.LocalPosition += localDelta;

			targetPose.SetLocal(rootIndex, rootPose);

			targetWorldPositions[rootIndex] =
				rootParentWorldPosition
				+ Vector3.Transform(
					rootPose.LocalPosition,
					rootParentWorldRotation);

			// The hips' parent frame moved: refresh the subtree below the
			// root from the current locals so downstream local conversions
			// (the hips write) use the moved frame.
			RefreshSubtreeWorlds(
				ctx,
				targetPose,
				targetBones,
				targetWorldRotations,
				targetWorldPositions,
				rootIndex);
		}

		// Re-evaluates the world positions/rotations of the subtree rooted
		// at the given bone from the locals currently in the target pose.
		// Used after ExtractToRoot moved the root so children (hips among
		// them) see the moved parent frame.
		private static void RefreshSubtreeWorlds(
			RetargetContext ctx,
			PoseState targetPose,
			BoneDefinition[] targetBones,
			Quaternion[] targetWorldRotations,
			Vector3[] targetWorldPositions,
			int subtreeRootIndex)
		{
			foreach (int i in ctx.Target.Descendants(subtreeRootIndex))
			{
				int parentIndex = targetBones[i].ParentIndex;

				BonePose pose = targetPose.Local[i];

				Quaternion parentRotation = targetWorldRotations[parentIndex];

				targetWorldRotations[i] = Quaternion.Normalize(
					parentRotation * pose.LocalRotation);

				targetWorldPositions[i] = targetWorldPositions[parentIndex]
					+ Vector3.Transform(pose.LocalPosition, parentRotation);
			}
		}

		// Walks from the bone's parent up to the root and returns the local
		// rotation delta (current vs rest) of the nearest mapped ancestor.
		// Identity when no mapped ancestor exists.
		private static Quaternion FindNearestMappedAncestorLocalDelta(
			RetargetContext ctx,
			int targetBoneIndex,
			BoneDefinition[] sourceBones,
			PoseState sourcePose,
			BoneMappingEntry[] entries,
			int[] mappingEntryByTargetBone,
			int[] sourceBoneByTargetBone)
		{
			foreach (int ancestor in ctx.Target.Ancestors(targetBoneIndex))
			{
				int entryIndex = mappingEntryByTargetBone[ancestor];

				if (entryIndex < 0)
				{
					continue;
				}

				int sourceIndex = sourceBoneByTargetBone[ancestor];

				if (sourceIndex < 0)
				{
					continue;
				}

				BoneDefinition sourceBone = sourceBones[sourceIndex];

				Quaternion currentLocal =
					Quaternion.Normalize(
						sourcePose.Local[sourceIndex].LocalRotation);

				Quaternion restLocal =
					Quaternion.Normalize(sourceBone.RestLocalRotation);

				return Quaternion.Normalize(
					currentLocal * Quaternion.Inverse(restLocal));
			}

			return Quaternion.Identity;
		}
	}
}
