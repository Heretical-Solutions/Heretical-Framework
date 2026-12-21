using System;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Skeleton;

namespace HereticalSolutions.AnimationRetargeting.Retargeting
{
	/// <summary>
	/// Everything the <c>PoseRetargeter</c> needs to retarget one or
	/// more frames: the source skeleton + per-frame pose, the target
	/// skeleton + output pose, the mapping profile, and the run settings.
	/// </summary>
	/// <remarks>
	/// <para>
	/// All reference fields must be assigned before the first retarget; the
	/// poses must match their skeletons' bone counts.
	/// </para>
	/// <para>
	/// The context caches two pieces of derived state, built by
	/// <see cref="Prepare"/> (invoked automatically by the retargeter):
	/// </para>
	/// <list type="bullet">
	/// <item>
	/// <description>a reverse lookup from target bone index (skeleton
	/// order) to the index of the <see cref="BoneMappingEntry"/> that
	/// drives it (<c>-1</c> when unmapped), built once per context so the
	/// per-frame pass is a plain array read;</description>
	/// </item>
	/// <item>
	/// <description>scratch world-transform arrays
	/// (<see cref="TargetWorldPositions"/> / <see cref="TargetWorldRotations"/>)
	/// the retargeter fills during its single parent-ordered pass. They are
	/// published for inspection and are valid after each
	/// <c>PoseRetargeter.RetargetFrame</c> call.</description>
	/// </item>
	/// </list>
	/// <para>
	/// When the skeletons, profile, or the profile's contents are swapped
	/// after preparation, call <see cref="Invalidate"/> (or
	/// <see cref="Prepare"/> again) to rebuild the caches.
	/// </para>
	/// <para>
	/// Reverse-lookup collisions (two entries claiming the same target
	/// bone) are resolved in favor of the later entry; the mapping
	/// validator reports such duplicates upstream.
	/// </para>
	/// </remarks>
	public sealed class RetargetContext
	{
		/// <summary>Per-frame input: the source skeleton.</summary>
		public SkeletonModel Source;

		/// <summary>
		/// Per-frame input: the source pose. The retargeter evaluates its
		/// world transforms on every frame.
		/// </summary>
		public PoseState SourcePose;

		/// <summary>The target skeleton.</summary>
		public SkeletonModel Target;

		/// <summary>
		/// Output: the target pose the retargeter writes per frame.
		/// Retargeted bones receive their solved local transform; unmapped
		/// bones receive the rest pose (or keep their current pose, per
		/// <see cref="RetargetSettings.IncludeUnmappedAsRest"/>).
		/// </summary>
		public PoseState TargetPose;

		/// <summary>The source→target mapping profile.</summary>
		public BoneMappingProfile Mapping;

		/// <summary>Run options.</summary>
		public RetargetSettings Settings;

		private bool _isPrepared;

		/// <summary>
		/// Per-target-bone index (skeleton order) of the mapping entry that
		/// drives it; <c>-1</c> when the bone is unmapped. Sized to
		/// <see cref="Target"/>'s bone count by <see cref="Prepare"/>.
		/// </summary>
		public int[] MappingEntryByTargetBone { get; private set; }

		/// <summary>
		/// Per-target-bone index (skeleton order) of the mapped source bone;
		/// <c>-1</c> when the bone is unmapped or its source bone id does
		/// not resolve on the source skeleton (treated as unmapped).
		/// </summary>
		public int[] SourceBoneByTargetBone { get; private set; }

		/// <summary>
		/// Per-target-bone world position computed by the retarget pass
		/// (valid after <c>PoseRetargeter.RetargetFrame</c>).
		/// </summary>
		public Vector3[] TargetWorldPositions { get; private set; }

		/// <summary>
		/// Per-target-bone world rotation computed by the retarget pass
		/// (valid after <c>PoseRetargeter.RetargetFrame</c>).
		/// </summary>
		public Quaternion[] TargetWorldRotations { get; private set; }

		/// <summary>
		/// <c>true</c> after <see cref="Prepare"/> built the lookup and
		/// scratch arrays.
		/// </summary>
		public bool IsPrepared
		{
			get => _isPrepared;
		}

		/// <summary>
		/// Builds (or rebuilds) the reverse lookup and the scratch world
		/// arrays. Idempotent. Called automatically by the retargeter when
		/// the context is not prepared.
		/// </summary>
		/// <exception cref="InvalidOperationException">
		/// A required field is unassigned, or a pose's bone count does not
		/// match its skeleton.
		/// </exception>
		public void Prepare()
		{
			if (Source == null)
			{
				throw new InvalidOperationException(
					"RetargetContext.Source is not assigned.");
			}

			if (SourcePose == null)
			{
				throw new InvalidOperationException(
					"RetargetContext.SourcePose is not assigned.");
			}

			if (Target == null)
			{
				throw new InvalidOperationException(
					"RetargetContext.Target is not assigned.");
			}

			if (TargetPose == null)
			{
				throw new InvalidOperationException(
					"RetargetContext.TargetPose is not assigned.");
			}

			if (Mapping == null)
			{
				throw new InvalidOperationException(
					"RetargetContext.Mapping is not assigned.");
			}

			if (Settings == null)
			{
				throw new InvalidOperationException(
					"RetargetContext.Settings is not assigned.");
			}

			if (SourcePose.Local.Length != Source.BoneCount)
			{
				throw new InvalidOperationException(
					$"SourcePose has {SourcePose.Local.Length} bones, " +
					$"the source skeleton has {Source.BoneCount}.");
			}

			if (TargetPose.Local.Length != Target.BoneCount)
			{
				throw new InvalidOperationException(
					$"TargetPose has {TargetPose.Local.Length} bones, " +
					$"the target skeleton has {Target.BoneCount}.");
			}

			int boneCount = Target.BoneCount;

			if (MappingEntryByTargetBone == null
				|| MappingEntryByTargetBone.Length != boneCount)
			{
				MappingEntryByTargetBone = new int[boneCount];
				SourceBoneByTargetBone = new int[boneCount];

				TargetWorldPositions = new Vector3[boneCount];
				TargetWorldRotations = new Quaternion[boneCount];
			}

			for (int i = 0; i < boneCount; i++)
			{
				MappingEntryByTargetBone[i] = -1;
				SourceBoneByTargetBone[i] = -1;
			}

			BoneMappingEntry[] entries = Mapping.Entries;

			for (int e = 0; e < entries.Length; e++)
			{
				string targetBoneId = entries[e].TargetBoneId;

				if (targetBoneId == null)
				{
					continue;
				}

				int targetIndex = Target.IndexOf(targetBoneId);

				if (targetIndex < 0)
				{
					continue;
				}

				MappingEntryByTargetBone[targetIndex] = e;

				SourceBoneByTargetBone[targetIndex] =
					Source.IndexOf(entries[e].SourceBoneId);
			}

			_isPrepared = true;
		}

		/// <summary>
		/// Drops the prepared state; the next retarget rebuilds it. Call
		/// after swapping skeletons, profile, or editing the profile's
		/// entries in place.
		/// </summary>
		public void Invalidate()
		{
			_isPrepared = false;
		}
	}
}
