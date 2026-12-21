using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Layers;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.AnimationRetargeting.Tests.Retargeting;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Layers
{
	/// <summary>
	/// <see cref="BoneLayer"/> resolution and <see cref="BoneLayerSet"/>
	/// lookup/validation against a fixture rig.
	/// </summary>
	[TestFixture]
	public class LayerTests
	{
		// hips
		// ├─ spine
		// │   └─ upperarm.L
		// │       └─ lowerarm.L
		// │           └─ hand.L
		// └─ upperleg.L
		//     └─ lowerleg.L
		private static SkeletonModel BuildRig()
		{
			return RetargetTestRigs.CreateRig(
				"hips",
				RetargetTestRigs.Bone(
					"hips", -1, new Vector3(0f, 1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"spine", 0, new Vector3(0f, 1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"upperarm.L", 1, new Vector3(0.2f, 0f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"lowerarm.L", 2, new Vector3(0.3f, 0f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"hand.L", 3, new Vector3(0.3f, 0f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"upperleg.L", 0, new Vector3(0.1f, -0.1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"lowerleg.L", 5, new Vector3(0f, -0.4f, 0f), Quaternion.Identity));
		}

		private static int[] SortedIndices(SkeletonModel skeleton, params string[] ids)
		{
			var indices = new int[ids.Length];

			for (int i = 0; i < ids.Length; i++)
			{
				indices[i] = skeleton.IndexOf(ids[i]);

				Assert.GreaterOrEqual(indices[i], 0, $"Bone '{ids[i]}' exists");
			}

			System.Array.Sort(indices);

			return indices;
		}

		[Test]
		public void ResolveIndices_ExplicitIds_ReturnsSortedResolvedIndices()
		{
			SkeletonModel skeleton = BuildRig();

			var layer = new BoneLayer
			{
				Name = "explicit",
				BoneIds = new[] { "hand.L", "spine", "hips" },
				IncludeDescendants = false
			};

			int[] indices = layer.ResolveIndices(skeleton);

			CollectionAssert.AreEqual(
				SortedIndices(skeleton, "hand.L", "spine", "hips"),
				indices);

			// Ascending order is part of the contract.
			for (int i = 1; i < indices.Length; i++)
			{
				Assert.Greater(indices[i], indices[i - 1], "Indices sorted");
			}
		}

		[Test]
		public void ResolveIndices_IncludeDescendants_ExpandsSubtrees()
		{
			SkeletonModel skeleton = BuildRig();

			var layer = new BoneLayer
			{
				Name = "arm",
				BoneIds = new[] { "upperarm.L" },
				IncludeDescendants = true
			};

			CollectionAssert.AreEqual(
				SortedIndices(skeleton, "upperarm.L", "lowerarm.L", "hand.L"),
				layer.ResolveIndices(skeleton));
		}

		[Test]
		public void ResolveIndices_OverlappingSubtrees_AreDeduplicated()
		{
			SkeletonModel skeleton = BuildRig();

			// spine's subtree already contains the whole arm chain; the
			// explicit arm root must not produce duplicates.
			var layer = new BoneLayer
			{
				Name = "overlap",
				BoneIds = new[] { "spine", "upperarm.L", "lowerarm.L" },
				IncludeDescendants = true
			};

			int[] indices = layer.ResolveIndices(skeleton);

			CollectionAssert.AreEqual(
				SortedIndices(
					skeleton,
					"spine", "upperarm.L", "lowerarm.L", "hand.L"),
				indices);

			CollectionAssert.AllItemsAreUnique(indices);
		}

		[Test]
		public void ResolveIndices_UnknownIds_AreSkippedAndReported()
		{
			SkeletonModel skeleton = BuildRig();

			var layer = new BoneLayer
			{
				Name = "partial",
				BoneIds = new[] { "nope", "spine", "also-nope" }
			};

			var unknownIds = new List<string>();

			int[] indices = layer.ResolveIndices(skeleton, unknownIds);

			CollectionAssert.AreEqual(
				SortedIndices(skeleton, "spine"),
				indices);

			CollectionAssert.AreEqual(
				new[] { "nope", "also-nope" },
				unknownIds);

			// The non-reporting overload resolves identically and does not
			// throw.
			CollectionAssert.AreEqual(
				indices,
				layer.ResolveIndices(skeleton));
		}

		[Test]
		public void ResolveIndices_NullBoneIds_ResolvesEmpty()
		{
			SkeletonModel skeleton = BuildRig();

			var layer = new BoneLayer
			{
				Name = "empty",
				BoneIds = null
			};

			Assert.AreEqual(0, layer.ResolveIndices(skeleton).Length);
		}

		[Test]
		public void Find_ReturnsFirstMatch_AndNullWhenMissing()
		{
			var first = new BoneLayer { Name = "arms" };
			var second = new BoneLayer { Name = "arms" };
			var legs = new BoneLayer { Name = "legs" };

			var set = new BoneLayerSet
			{
				Layers = new[] { first, legs, second }
			};

			Assert.AreSame(first, set.Find("arms"), "First match wins");
			Assert.AreSame(legs, set.Find("legs"));
			Assert.IsNull(set.Find("missing"));
			Assert.IsNull(set.Find(null));
		}

		[Test]
		public void Validate_ValidSet_ReturnsTrueWithNoIssues()
		{
			SkeletonModel skeleton = BuildRig();

			var set = new BoneLayerSet
			{
				Layers = new[]
				{
					new BoneLayer
					{
						Name = "arm",
						BoneIds = new[] { "upperarm.L" },
						IncludeDescendants = true
					},
					new BoneLayer
					{
						Name = "leg",
						BoneIds = new[] { "upperleg.L", "lowerleg.L" }
					}
				}
			};

			Assert.IsTrue(set.Validate(skeleton, out string[] issues));

			Assert.AreEqual(0, issues.Length);
		}

		[Test]
		public void Validate_ReportsUnknownIdsAndDuplicateNames()
		{
			SkeletonModel skeleton = BuildRig();

			var set = new BoneLayerSet
			{
				Layers = new[]
				{
					new BoneLayer
					{
						Name = "arms",
						BoneIds = new[] { "upperarm.L", "no-such-bone" }
					},
					new BoneLayer
					{
						Name = "arms",
						BoneIds = new[] { "lowerarm.L" }
					}
				}
			};

			Assert.IsFalse(set.Validate(skeleton, out string[] issues));

			Assert.AreEqual(2, issues.Length);

			StringAssert.Contains(
				"no-such-bone",
				string.Join("\n", issues));

			StringAssert.Contains(
				"Duplicate layer name 'arms'",
				string.Join("\n", issues));
		}
	}
}
