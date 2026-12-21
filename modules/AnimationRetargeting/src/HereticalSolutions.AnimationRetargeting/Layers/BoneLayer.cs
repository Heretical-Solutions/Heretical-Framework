using System;
using System.Collections.Generic;

using HereticalSolutions.AnimationRetargeting.Skeleton;

namespace HereticalSolutions.AnimationRetargeting.Layers
{
	/// <summary>
	/// A named, weighted subset of a skeleton's bones (architecture doc §7): the data half of layer masking and partial retargeting.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The layer is a plain DTO: bone membership is authored as stable bone
	/// ids (<see cref="BoneIds"/>) and resolved against a concrete
	/// <see cref="SkeletonModel"/> at use time via
	/// <see cref="ResolveIndices(SkeletonModel, List{string})"/>. With
	/// <see cref="IncludeDescendants"/> set, every listed bone's whole
	/// subtree is pulled into the layer (classic "arm", "leg", "spine"
	/// layers name the chain root only).
	/// </para>
	/// <para>
	/// The layer itself is skeleton-agnostic — the same "LeftArm" layer
	/// instance can be resolved against any rig. Bone ids that do not exist
	/// on the skeleton being resolved are SKIPPED (never an exception) and
	/// reported through the <c>unknownIds</c> overload, so a partially
	/// matching layer still masks the bones it does match.
	/// </para>
	/// <para>
	/// <see cref="Weight"/> is the layer's own blend weight in [0, 1];
	/// consumers (e.g. <see cref="Passes.LayerMaskPass"/>) combine it with
	/// their per-run weights.
	/// </para>
	/// </remarks>
	public sealed class BoneLayer
	{
		/// <summary>
		/// Display / lookup name. Expected unique within a
		/// <see cref="BoneLayerSet"/> (duplicates are reported by
		/// <see cref="BoneLayerSet.Validate"/>; <see cref="BoneLayerSet.Find"/>
		/// resolves to the first match).
		/// </summary>
		public string Name;

		/// <summary>
		/// Ids of the bones the layer covers, expressed against the
		/// skeleton the layer is resolved on. May be <c>null</c> or empty
		/// (the layer then covers no bones).
		/// </summary>
		public string[] BoneIds;

		/// <summary>
		/// The layer's own blend weight in [0, 1]. Default 1 (full
		/// strength). Consumers clamp and combine it with their own
		/// weights.
		/// </summary>
		public float Weight = 1f;

		/// <summary>
		/// When <c>true</c>, every bone listed in <see cref="BoneIds"/>
		/// expands to its whole subtree (the bone itself plus all
		/// descendants). When <c>false</c>, only the listed bones are
		/// covered.
		/// </summary>
		public bool IncludeDescendants;

		/// <summary>
		/// Resolves <see cref="BoneIds"/> against
		/// <paramref name="skeleton"/> and returns the covered bone indices
		/// (skeleton order), deduplicated and sorted ascending. Unknown
		/// bone ids are skipped silently.
		/// </summary>
		/// <remarks>
		/// This overload allocates nothing beyond the result array. Use
		/// <see cref="ResolveIndices(SkeletonModel, List{string})"/> to
		/// observe which ids failed to resolve.
		/// </remarks>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="skeleton"/> is <c>null</c>.
		/// </exception>
		public int[] ResolveIndices(SkeletonModel skeleton)
		{
			return ResolveIndices(skeleton, null);
		}

		/// <summary>
		/// Resolves <see cref="BoneIds"/> against
		/// <paramref name="skeleton"/> and returns the covered bone indices
		/// (skeleton order), deduplicated and sorted ascending.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Unknown bone ids are SKIPPED: each unresolved id is appended to
		/// <paramref name="unknownIds"/> (when non-<c>null</c>) in the
		/// order it appears in <see cref="BoneIds"/> and otherwise ignored.
		/// The list is appended to, not cleared — the caller clears it
		/// before reuse.
		/// </para>
		/// <para>
		/// Cached pattern: resolution allocates the result array (and the
		/// visitation scratch) per call, which is acceptable for per-layer
		/// setup; consumers that resolve every frame (none in v1 — the
		/// layer pass resolves once per retarget context) should cache the
		/// returned array, and callers validating whole
		/// <see cref="BoneLayerSet"/>s should reuse a single
		/// <paramref name="unknownIds"/> list across layers.
		/// </para>
		/// </remarks>
		/// <param name="skeleton">The skeleton to resolve against.</param>
		/// <param name="unknownIds">
		/// Receives the ids that do not exist on
		/// <paramref name="skeleton"/>, or <c>null</c> to skip reporting.
		/// </param>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="skeleton"/> is <c>null</c>.
		/// </exception>
		public int[] ResolveIndices(
			SkeletonModel skeleton,
			List<string> unknownIds)
		{
			if (skeleton == null)
			{
				throw new ArgumentNullException(nameof(skeleton));
			}

			int boneCount = skeleton.BoneCount;

			var visited = new bool[boneCount];

			if (BoneIds != null)
			{
				for (int i = 0; i < BoneIds.Length; i++)
				{
					string boneId = BoneIds[i];

					int index = skeleton.IndexOf(boneId);

					if (index < 0)
					{
						unknownIds?.Add(boneId);

						continue;
					}

					visited[index] = true;

					if (IncludeDescendants)
					{
						foreach (int descendant in skeleton.Descendants(index))
						{
							visited[descendant] = true;
						}
					}
				}
			}

			int covered = 0;

			for (int i = 0; i < boneCount; i++)
			{
				if (visited[i])
				{
					covered++;
				}
			}

			var result = new int[covered];

			int write = 0;

			for (int i = 0; i < boneCount; i++)
			{
				if (visited[i])
				{
					result[write++] = i;
				}
			}

			return result;
		}
	}
}
