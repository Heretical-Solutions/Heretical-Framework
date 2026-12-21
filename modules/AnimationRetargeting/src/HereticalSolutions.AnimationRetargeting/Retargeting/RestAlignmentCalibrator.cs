using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.Math;

namespace HereticalSolutions.AnimationRetargeting.Retargeting
{
	/// <summary>
	/// Calibration helper: fills a profile's alignment-rotation
	/// dictionaries
	/// (<see cref="BoneMappingProfile.SourceAlignmentRotations"/> /
	/// <see cref="BoneMappingProfile.TargetAlignmentRotations"/>) from the
	/// rest poses of a source/target skeleton pair.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Rigs disagree about which local axis runs along the bone (the old
	/// toolbox's "sanitize" pass existed for this). Per mapped bone pair
	/// (s→t), the calibrator computes the bone's world-space rest
	/// direction and stores the shortest-arc rotation taking the source
	/// direction onto the target direction — the same value as both the
	/// pair's A_s (keyed by source bone id) and its A_t (keyed by target
	/// bone id). When the directions already align within epsilon,
	/// identity is stored (the transfer math treats identity as the plain
	/// delta formula).
	/// </para>
	/// <para>
	/// The bone's rest direction is the world-space offset toward its
	/// first child. Leaf bones have no child direction, so the incoming
	/// direction (the offset from the parent to the bone itself) is used
	/// as the surrogate — leaf orientation matters most exactly there
	/// (hands, feet, head). A parentless leaf (a single-bone rig) and
	/// degenerate directions (a bone sitting exactly on its parent/child)
	/// are skipped and receive no entry (identity is implied).
	/// </para>
	/// <para>
	/// The calibration captures the bone-AXIS convention only; twist
	/// conventions around the bone axis are out of its reach (the
	/// direction is invariant to them).
	/// </para>
	/// <para>
	/// Calling <see cref="Calibrate"/> again re-derives the entries for
	/// the pairs it processes; entries for bones it does not process are
	/// left untouched.
	/// </para>
	/// </remarks>
	public static class RestAlignmentCalibrator
	{
		/// <summary>
		/// Computes and stores the alignment rotations for every mapped
		/// pair of <paramref name="profile"/> whose bones both resolve on
		/// their skeletons and have a usable rest child-direction.
		/// </summary>
		/// <param name="profile">The mapping profile to fill.</param>
		/// <param name="source">The source skeleton.</param>
		/// <param name="target">The target skeleton.</param>
		/// <exception cref="ArgumentNullException">
		/// Any argument is <c>null</c>.
		/// </exception>
		public static void Calibrate(
			BoneMappingProfile profile,
			SkeletonModel source,
			SkeletonModel target)
		{
			if (profile == null)
			{
				throw new ArgumentNullException(nameof(profile));
			}

			if (source == null)
			{
				throw new ArgumentNullException(nameof(source));
			}

			if (target == null)
			{
				throw new ArgumentNullException(nameof(target));
			}

			Dictionary<string, Quaternion> sourceAlignments =
				profile.SourceAlignmentRotations;

			Dictionary<string, Quaternion> targetAlignments =
				profile.TargetAlignmentRotations;

			BoneMappingEntry[] entries = profile.Entries;

			for (int e = 0; e < entries.Length; e++)
			{
				BoneMappingEntry entry = entries[e];

				if (entry.TargetBoneId == null)
				{
					continue;
				}

				int sourceIndex = source.IndexOf(entry.SourceBoneId);
				int targetIndex = target.IndexOf(entry.TargetBoneId);

				if (sourceIndex < 0 || targetIndex < 0)
				{
					continue;
				}

				if (!TryGetRestBoneDirection(
						source, sourceIndex, out Vector3 sourceDirection)
					|| !TryGetRestBoneDirection(
						target, targetIndex, out Vector3 targetDirection))
				{
					continue;
				}

				Quaternion alignment =
					NumericsHelpers.FromToRotation(
						sourceDirection,
						targetDirection);

				sourceAlignments[entry.SourceBoneId] = alignment;
				targetAlignments[entry.TargetBoneId] = alignment;
			}
		}

		// World-space rest direction along the bone: toward its first
		// child, or — for a leaf — the incoming direction (parent → bone)
		// as the surrogate. False when the direction is degenerate (a bone
		// sitting exactly on its parent/child) or does not exist (a
		// parentless leaf).
		private static bool TryGetRestBoneDirection(
			SkeletonModel skeleton,
			int boneIndex,
			out Vector3 direction)
		{
			foreach (int child in skeleton.Descendants(boneIndex))
			{
				// The first emitted descendant of a depth-first topological
				// order whose parent is the bone itself is its first child.
				if (skeleton.Bones[child].ParentIndex != boneIndex)
				{
					continue;
				}

				return TryNormalize(
					skeleton.RestWorldPositions[child]
					- skeleton.RestWorldPositions[boneIndex],
					out direction);
			}

			int parentIndex = skeleton.Bones[boneIndex].ParentIndex;

			if (parentIndex < 0)
			{
				direction = Vector3.Zero;

				return false;
			}

			return TryNormalize(
				skeleton.RestWorldPositions[boneIndex]
				- skeleton.RestWorldPositions[parentIndex],
				out direction);
		}

		private static bool TryNormalize(Vector3 offset, out Vector3 direction)
		{
			if (offset.LengthSquared()
				< NumericsHelpers.EPSILON * NumericsHelpers.EPSILON)
			{
				direction = Vector3.Zero;

				return false;
			}

			direction = Vector3.Normalize(offset);

			return true;
		}
	}
}
