using System;
using System.Collections.Generic;

namespace HereticalSolutions.AnimationRetargeting.Skeleton
{
	/// <summary>
	/// Default <see cref="ISkeletonFactory"/>: validates the bone list,
	/// topologically sorts it (depth-first, parents before children,
	/// subtrees contiguous), remaps parent indices into the sorted order and
	/// builds the <see cref="SkeletonModel"/>.
	/// </summary>
	public sealed class SkeletonFactory : ISkeletonFactory
	{
		/// <inheritdoc/>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="bones"/> or <paramref name="rootBoneId"/> is
		/// <c>null</c>, or a bone or bone id is <c>null</c>.
		/// </exception>
		/// <exception cref="ArgumentException">
		/// The list is empty, a bone id is duplicated, a parent index is out
		/// of range or self-referencing, <paramref name="rootBoneId"/> is
		/// unknown or does not identify the single parent-less bone, or the
		/// hierarchy contains a cycle / disconnected bones.
		/// </exception>
		public SkeletonModel Create(
			IReadOnlyList<BoneDefinition> bones,
			string rootBoneId)
		{
			if (bones == null)
			{
				throw new ArgumentNullException(nameof(bones));
			}

			if (rootBoneId == null)
			{
				throw new ArgumentNullException(nameof(rootBoneId));
			}

			int count = bones.Count;

			if (count == 0)
			{
				throw new ArgumentException(
					"Skeleton requires at least one bone.",
					nameof(bones));
			}

			// --- Validation: ids, parent indices, single root. ---

			var indexById = new Dictionary<string, int>(count);

			int rootIndex = -1;

			for (int i = 0; i < count; i++)
			{
				BoneDefinition bone = bones[i];

				if (bone == null)
				{
					throw new ArgumentNullException(
						nameof(bones),
						$"Bone at index {i} is null.");
				}

				if (string.IsNullOrEmpty(bone.Id))
				{
					throw new ArgumentException(
						$"Bone at index {i} has no id.",
						nameof(bones));
				}

				if (!indexById.TryAdd(bone.Id, i))
				{
					throw new ArgumentException(
						$"Duplicate bone id '{bone.Id}'.",
						nameof(bones));
				}

				int parentIndex = bone.ParentIndex;

				if (parentIndex >= count || parentIndex < -1)
				{
					throw new ArgumentException(
						$"Bone '{bone.Id}' (index {i}) has parent index " +
						$"{parentIndex}, which is out of range (bone count {count}).",
						nameof(bones));
				}

				if (parentIndex == i)
				{
					throw new ArgumentException(
						$"Bone '{bone.Id}' (index {i}) is its own parent.",
						nameof(bones));
				}

				if (parentIndex == -1)
				{
					if (rootIndex != -1)
					{
						throw new ArgumentException(
							$"Multiple root bones: '{bones[rootIndex].Id}' " +
							$"(index {rootIndex}) and '{bone.Id}' (index {i}). " +
							$"A skeleton must have exactly one root.",
							nameof(bones));
					}

					rootIndex = i;
				}
			}

			if (rootIndex == -1)
			{
				throw new ArgumentException(
					"No root bone: exactly one bone must have parent index -1 " +
					"(a missing root usually indicates a cycle).",
					nameof(bones));
			}

			if (!indexById.TryGetValue(rootBoneId, out int declaredRootIndex))
			{
				throw new ArgumentException(
					$"Root bone id '{rootBoneId}' does not match any bone.",
					nameof(rootBoneId));
			}

			if (declaredRootIndex != rootIndex)
			{
				throw new ArgumentException(
					$"Root bone id '{rootBoneId}' identifies bone " +
					$"'{bones[declaredRootIndex].Id}', which is not the " +
					$"parent-less root ('{bones[rootIndex].Id}').",
					nameof(rootBoneId));
			}

			// --- Topological sort: depth-first from the root, so parents
			// precede children and every subtree occupies a contiguous span
			// (used by SkeletonModel's allocation-free Descendants walk).
			// Bones unreachable from the root (cycles not containing the
			// root, disconnected trees) are detected via the visit count. ---

			var childrenByParent = new List<int>[count];

			for (int i = 0; i < count; i++)
			{
				int parentIndex = bones[i].ParentIndex;

				if (parentIndex >= 0)
				{
					(childrenByParent[parentIndex] ??= new List<int>()).Add(i);
				}
			}

			var oldToNew = new int[count];

			var sorted = new BoneDefinition[count];

			int sortedCount = 0;

			Visit(rootIndex);

			void Visit(int oldIndex)
			{
				int newIndex = sortedCount++;

				oldToNew[oldIndex] = newIndex;

				sorted[newIndex] = Copy(bones[oldIndex]);

				List<int> children = childrenByParent[oldIndex];

				if (children != null)
				{
					for (int i = 0; i < children.Count; i++)
					{
						Visit(children[i]);
					}
				}
			}

			if (sortedCount != count)
			{
				throw new ArgumentException(
					$"Bone hierarchy is disconnected or contains a cycle: " +
					$"only {sortedCount} of {count} bones are reachable from " +
					$"root '{rootBoneId}'.",
					nameof(bones));
			}

			// Remap parent indices into the sorted order.
			for (int i = 0; i < count; i++)
			{
				int oldParent = sorted[i].ParentIndex;

				sorted[i].ParentIndex = oldParent >= 0 ? oldToNew[oldParent] : -1;
			}

			return new SkeletonModel(sorted, rootBoneId);
		}

		private static BoneDefinition Copy(BoneDefinition source)
		{
			return new BoneDefinition
			{
				Id = source.Id,
				Name = source.Name,
				ParentIndex = source.ParentIndex,
				RestLocalPosition = source.RestLocalPosition,
				RestLocalRotation = source.RestLocalRotation,
				RestLocalScale = source.RestLocalScale,
				Role = source.Role,
				RetargetEnabled = source.RetargetEnabled
			};
		}
	}
}
