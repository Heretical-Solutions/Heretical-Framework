using System;
using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.AnimationRetargeting.Skeleton
{
	/// <summary>
	/// Engine-agnostic skeletal model: a topologically sorted bone list
	/// (parents before children) with build-time computed world rest caches.
	/// </summary>
	/// <remarks>
	/// Instances are produced by <c>SkeletonFactory</c>, which
	/// validates the input hierarchy (parents in range and before their
	/// children, exactly one root, no cycles) and computes the world rest
	/// transforms. World rest scale is retained internally for the FK rest
	/// composition; only positions and rotations are exposed as caches.
	/// </remarks>
	public sealed class SkeletonModel
	{
		private readonly Dictionary<string, int> _indexById;

		// Per-bone contiguous subtree sizes in the topologically sorted bone
		// array (depth-first emission order) — the bones of the subtree rooted
		// at index i occupy the contiguous span (i, i + _subtreeSize[i]).
		private readonly int[] _subtreeSize;

		// World rest scales, kept for the internal rest FK composition.
		private readonly Vector3[] _restWorldScales;

		private int _hipsBoneIndex = -1;

		/// <summary>
		/// Assembles a skeleton model from already-validated, topologically
		/// sorted bones. Prefer <c>SkeletonFactory.Create</c>, which
		/// performs the validation and sorting.
		/// </summary>
		/// <param name="topologicallySortedBones">
		/// Bone definitions ordered parents-before-children, with
		/// <see cref="BoneDefinition.ParentIndex"/> already expressed in that
		/// same order. Ownership of the array is transferred to the model
		/// (the array is stored, not copied).
		/// </param>
		/// <param name="rootBoneId">Id of the root bone.</param>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="topologicallySortedBones"/> or
		/// <paramref name="rootBoneId"/> is <c>null</c>.
		/// </exception>
		/// <exception cref="ArgumentException">
		/// The bone list is empty, ids are missing or duplicated, a parent
		/// index does not point at an earlier bone, or
		/// <paramref name="rootBoneId"/> does not identify the single
		/// parent-less bone.
		/// </exception>
		public SkeletonModel(
			BoneDefinition[] topologicallySortedBones,
			string rootBoneId)
		{
			if (topologicallySortedBones == null)
			{
				throw new ArgumentNullException(nameof(topologicallySortedBones));
			}

			if (rootBoneId == null)
			{
				throw new ArgumentNullException(nameof(rootBoneId));
			}

			if (topologicallySortedBones.Length == 0)
			{
				throw new ArgumentException(
					"Skeleton requires at least one bone.",
					nameof(topologicallySortedBones));
			}

			Bones = topologicallySortedBones;
			RootBoneId = rootBoneId;

			_indexById = new Dictionary<string, int>(Bones.Length);

			for (int i = 0; i < Bones.Length; i++)
			{
				BoneDefinition bone = Bones[i];

				if (bone == null || string.IsNullOrEmpty(bone.Id))
				{
					throw new ArgumentException(
						$"Bone at index {i} has no id.",
						nameof(topologicallySortedBones));
				}

				if (_indexById.ContainsKey(bone.Id))
				{
					throw new ArgumentException(
						$"Duplicate bone id '{bone.Id}'.",
						nameof(topologicallySortedBones));
				}

				_indexById.Add(bone.Id, i);

				int parentIndex = bone.ParentIndex;

				if (parentIndex >= i || parentIndex < -1)
				{
					throw new ArgumentException(
						$"Bone '{bone.Id}' (index {i}) has parent index " +
						$"{parentIndex}, which is not a preceding bone. " +
						$"Bones must be topologically sorted (parents before " +
						$"children); use SkeletonFactory.Create to build from " +
						$"unsorted input.",
						nameof(topologicallySortedBones));
				}
			}

			if (!_indexById.TryGetValue(RootBoneId, out int rootIndex)
				|| Bones[rootIndex].ParentIndex != -1)
			{
				throw new ArgumentException(
					$"Root bone id '{RootBoneId}' does not identify the " +
					$"skeleton root (the single bone with parent index -1).",
					nameof(rootBoneId));
			}

			_subtreeSize = ComputeSubtreeSizes(Bones);

			// World rest caches, computed once here (the model is immutable
			// after build; only the hips binding may change).
			RestWorldPositions = new Vector3[Bones.Length];
			RestWorldRotations = new Quaternion[Bones.Length];
			_restWorldScales = new Vector3[Bones.Length];

			ComputeWorldRest();
		}

		/// <summary>
		/// Bones of the skeleton, topologically sorted (parents first).
		/// <see cref="BoneDefinition.ParentIndex"/> values are expressed in
		/// this sorted order.
		/// </summary>
		public BoneDefinition[] Bones { get; }

		/// <summary>Number of bones in the skeleton.</summary>
		public int BoneCount
		{
			get => Bones.Length;
		}

		/// <summary>Id of the root bone (the bone with parent index -1).</summary>
		public string RootBoneId { get; }

		/// <summary>
		/// Id of the hips bone. Set by mapping/calibration (post-build); also
		/// recomputes <see cref="HipsRestHeight"/>. May be set to <c>null</c>
		/// to clear the binding (height resets to 0).
		/// </summary>
		/// <exception cref="ArgumentException">
		/// The id does not identify a bone of this skeleton.
		/// </exception>
		public string HipsBoneId
		{
			get => _hipsBoneIndex >= 0 ? Bones[_hipsBoneIndex].Id : null;

			set
			{
				if (value == null)
				{
					_hipsBoneIndex = -1;
					HipsRestHeight = 0f;

					return;
				}

				int index = IndexOf(value);

				if (index < 0)
				{
					throw new ArgumentException(
						$"Hips bone id '{value}' is not part of this skeleton.",
						nameof(value));
				}

				_hipsBoneIndex = index;

				// |world Y of hips at rest| — assumes a Y-up skeleton, i.e.
				// the rest world position's Y component measures hip height
				// above ground. Rigs authored with a different up axis must
				// be normalized before build.
				HipsRestHeight = MathF.Abs(RestWorldPositions[index].Y);
			}
		}

		/// <summary>
		/// |world Y of the hips bone at rest|, for translation scaling
		/// (proportion model). Recomputed whenever <see cref="HipsBoneId"/>
		/// is set; assumes a Y-up skeleton (see <see cref="HipsBoneId"/>).
		/// </summary>
		public float HipsRestHeight { get; private set; }

		/// <summary>World-space rest positions, computed once at build.</summary>
		public Vector3[] RestWorldPositions { get; }

		/// <summary>World-space rest rotations, computed once at build.</summary>
		public Quaternion[] RestWorldRotations { get; }

		/// <summary>
		/// Index of the bone with the given id, or <c>-1</c> when no such
		/// bone exists.
		/// </summary>
		public int IndexOf(string id)
		{
			if (id == null)
			{
				return -1;
			}

			return _indexById.TryGetValue(id, out int index) ? index : -1;
		}

		/// <summary>
		/// Enumerates the ancestors of <paramref name="boneIndex"/> from the
		/// parent up to the root (the bone itself is not included).
		/// </summary>
		/// <remarks>
		/// Allocation-free: the returned walker is a struct and its
		/// pattern-based <c>foreach</c> enumerator does not box.
		/// </remarks>
		/// <exception cref="ArgumentOutOfRangeException">
		/// <paramref name="boneIndex"/> is not a valid bone index.
		/// </exception>
		public AncestorWalker Ancestors(int boneIndex)
		{
			ValidateBoneIndex(boneIndex);

			return new AncestorWalker(Bones, boneIndex);
		}

		/// <summary>
		/// Enumerates the descendants of <paramref name="boneIndex"/> in
		/// topological (array) order. The bone itself is not included.
		/// </summary>
		/// <remarks>
		/// Allocation-free: the returned walker is a struct and its
		/// pattern-based <c>foreach</c> enumerator does not box. Descendants
		/// occupy a contiguous span after the bone in the depth-first
		/// topological order, so enumeration is a plain index walk.
		/// </remarks>
		/// <exception cref="ArgumentOutOfRangeException">
		/// <paramref name="boneIndex"/> is not a valid bone index.
		/// </exception>
		public DescendantWalker Descendants(int boneIndex)
		{
			ValidateBoneIndex(boneIndex);

			return new DescendantWalker(
				boneIndex + 1,
				boneIndex + _subtreeSize[boneIndex]);
		}

		/// <summary>
		/// <c>true</c> when <paramref name="child"/> lies in the subtree of
		/// <paramref name="ancestor"/> (strictly below it).
		/// </summary>
		public bool IsDescendantOf(int child, int ancestor)
		{
			ValidateBoneIndex(child);
			ValidateBoneIndex(ancestor);

			return child > ancestor
				&& child < ancestor + _subtreeSize[ancestor];
		}

		private void ComputeWorldRest()
		{
			for (int i = 0; i < Bones.Length; i++)
			{
				BoneDefinition bone = Bones[i];

				int parentIndex = bone.ParentIndex;

				if (parentIndex < 0)
				{
					RestWorldPositions[i] = bone.RestLocalPosition;
					RestWorldRotations[i] = Quaternion.Normalize(bone.RestLocalRotation);
					_restWorldScales[i] = bone.RestLocalScale;
				}
				else
				{
					Quaternion parentRotation = RestWorldRotations[parentIndex];
					Vector3 parentScale = _restWorldScales[parentIndex];

					RestWorldPositions[i] = RestWorldPositions[parentIndex]
						+ Vector3.Transform(
							bone.RestLocalPosition * parentScale,
							parentRotation);

					RestWorldRotations[i] = Quaternion.Normalize(
						parentRotation * bone.RestLocalRotation);

					_restWorldScales[i] = parentScale * bone.RestLocalScale;
				}
			}
		}

		private static int[] ComputeSubtreeSizes(BoneDefinition[] bones)
		{
			int[] sizes = new int[bones.Length];

			for (int i = 0; i < sizes.Length; i++)
			{
				sizes[i] = 1;
			}

			// Parents precede children, so walking backwards accumulates each
			// subtree's size into its parent after the subtree was counted.
			for (int i = bones.Length - 1; i > 0; i--)
			{
				int parentIndex = bones[i].ParentIndex;

				if (parentIndex >= 0)
				{
					sizes[parentIndex] += sizes[i];
				}
			}

			return sizes;
		}

		private void ValidateBoneIndex(int boneIndex)
		{
			if ((uint)boneIndex >= (uint)Bones.Length)
			{
				throw new ArgumentOutOfRangeException(
					nameof(boneIndex),
					$"Bone index {boneIndex} is out of range (BoneCount {Bones.Length}).");
			}
		}

		/// <summary>
		/// Allocation-free ancestor enumerator (struct). Supports the
		/// <c>foreach</c> pattern without boxing.
		/// </summary>
		public struct AncestorWalker
		{
			private readonly BoneDefinition[] _bones;

			private int _current;

			internal AncestorWalker(BoneDefinition[] bones, int boneIndex)
			{
				_bones = bones;
				_current = boneIndex;
			}

			/// <summary>Current ancestor bone index.</summary>
			public int Current
			{
				get => _current;
			}

			/// <summary>Advances to the next ancestor (parent → root).</summary>
			public bool MoveNext()
			{
				int parent = _bones[_current].ParentIndex;

				if (parent < 0)
				{
					return false;
				}

				_current = parent;

				return true;
			}

			/// <summary>Pattern-based enumerator support.</summary>
			public AncestorWalker GetEnumerator()
			{
				return this;
			}
		}

		/// <summary>
		/// Allocation-free descendant enumerator (struct) over the contiguous
		/// subtree span. Supports the <c>foreach</c> pattern without boxing.
		/// </summary>
		public struct DescendantWalker
		{
			private readonly int _lastExclusive;

			private int _current;

			internal DescendantWalker(int first, int lastExclusive)
			{
				_lastExclusive = lastExclusive;
				_current = first - 1;
			}

			/// <summary>Current descendant bone index.</summary>
			public int Current
			{
				get => _current;
			}

			/// <summary>Advances to the next descendant (array order).</summary>
			public bool MoveNext()
			{
				_current++;

				return _current < _lastExclusive;
			}

			/// <summary>Pattern-based enumerator support.</summary>
			public DescendantWalker GetEnumerator()
			{
				return this;
			}
		}
	}
}
