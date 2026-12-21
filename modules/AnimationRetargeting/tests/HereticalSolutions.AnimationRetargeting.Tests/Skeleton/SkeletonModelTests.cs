using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Skeleton;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Skeleton
{
	[TestFixture]
	public class SkeletonModelTests
	{
		private const float TOLERANCE = 1e-5f;

		private static BoneDefinition Bone(
			string id,
			int parentIndex,
			Vector3 restLocalPosition,
			Quaternion restLocalRotation = default,
			Vector3 restLocalScale = default)
		{
			return new BoneDefinition
			{
				Id = id,
				Name = id,
				ParentIndex = parentIndex,
				RestLocalPosition = restLocalPosition,
				RestLocalRotation =
					restLocalRotation.Equals(default(Quaternion))
						? Quaternion.Identity
						: restLocalRotation,
				RestLocalScale =
					restLocalScale.Equals(default(Vector3))
						? Vector3.One
						: restLocalScale,
				Role = BoneRole.Deforming,
				RetargetEnabled = true
			};
		}

		#region Build validation

		[Test]
		public void Create_NullBoneList_Throws()
		{
			var factory = new SkeletonFactory();

			Assert.Throws<ArgumentNullException>(
				() => factory.Create(null, "root"));
		}

		[Test]
		public void Create_EmptyBoneList_Throws()
		{
			var factory = new SkeletonFactory();

			Assert.Throws<ArgumentException>(
				() => factory.Create(new BoneDefinition[0], "root"));
		}

		[Test]
		public void Create_ParentIndexOutOfRange_Throws()
		{
			var factory = new SkeletonFactory();

			var bones = new[]
			{
				Bone("root", -1, Vector3.Zero),
				Bone("child", 5, Vector3.Zero) // out of range
			};

			ArgumentException exception = Assert.Throws<ArgumentException>(
				() => factory.Create(bones, "root"));

			StringAssert.Contains("out of range", exception.Message);
		}

		[Test]
		public void Create_SelfParent_Throws()
		{
			var factory = new SkeletonFactory();

			var bones = new[]
			{
				Bone("root", -1, Vector3.Zero),
				Bone("child", 1, Vector3.Zero) // parent of itself
			};

			ArgumentException exception = Assert.Throws<ArgumentException>(
				() => factory.Create(bones, "root"));

			StringAssert.Contains("own parent", exception.Message);
		}

		[Test]
		public void Create_Cycle_Throws()
		{
			var factory = new SkeletonFactory();

			// a <-> b cycle, plus a valid root: no single parent-less chain
			// covers all bones, so the visit count detects the cycle.
			var bones = new[]
			{
				Bone("a", 1, Vector3.Zero),
				Bone("b", 0, Vector3.Zero),
				Bone("root", -1, Vector3.Zero)
			};

			ArgumentException exception = Assert.Throws<ArgumentException>(
				() => factory.Create(bones, "root"));

			StringAssert.Contains("cycle", exception.Message);
		}

		[Test]
		public void Create_CycleWithoutRoot_Throws()
		{
			var factory = new SkeletonFactory();

			// Pure cycle: no root at all.
			var bones = new[]
			{
				Bone("a", 1, Vector3.Zero),
				Bone("b", 0, Vector3.Zero)
			};

			ArgumentException exception = Assert.Throws<ArgumentException>(
				() => factory.Create(bones, "a"));

			StringAssert.Contains("No root bone", exception.Message);
		}

		[Test]
		public void Create_MultipleRoots_Throws()
		{
			var factory = new SkeletonFactory();

			var bones = new[]
			{
				Bone("rootA", -1, Vector3.Zero),
				Bone("rootB", -1, Vector3.Zero)
			};

			ArgumentException exception = Assert.Throws<ArgumentException>(
				() => factory.Create(bones, "rootA"));

			StringAssert.Contains("Multiple root bones", exception.Message);
		}

		[Test]
		public void Create_RootBoneIdIsNotTheParentlessBone_Throws()
		{
			var factory = new SkeletonFactory();

			var bones = new[]
			{
				Bone("root", -1, Vector3.Zero),
				Bone("child", 0, Vector3.Zero)
			};

			// "child" exists but is not the single parent-less root.
			Assert.Throws<ArgumentException>(
				() => factory.Create(bones, "child"));
		}

		[Test]
		public void Create_UnknownRootBoneId_Throws()
		{
			var factory = new SkeletonFactory();

			var bones = new[]
			{
				Bone("root", -1, Vector3.Zero)
			};

			Assert.Throws<ArgumentException>(
				() => factory.Create(bones, "missing"));
		}

		[Test]
		public void Create_DuplicateIds_Throws()
		{
			var factory = new SkeletonFactory();

			var bones = new[]
			{
				Bone("root", -1, Vector3.Zero),
				Bone("root", 0, Vector3.Zero)
			};

			Assert.Throws<ArgumentException>(
				() => factory.Create(bones, "root"));
		}

		#endregion

		#region Topological sorting

		[Test]
		public void Create_UnsortedInput_SortsParentsFirst()
		{
			var factory = new SkeletonFactory();

			// Child listed before its parent; input order must not matter.
			var bones = new[]
			{
				Bone("child", 1, new Vector3(0f, 1f, 0f)),
				Bone("root", -1, Vector3.Zero)
			};

			SkeletonModel skeleton = factory.Create(bones, "root");

			Assert.AreEqual("root", skeleton.Bones[0].Id);
			Assert.AreEqual("child", skeleton.Bones[1].Id);

			// Parent indices are remapped into the sorted order.
			Assert.AreEqual(-1, skeleton.Bones[0].ParentIndex);
			Assert.AreEqual(0, skeleton.Bones[1].ParentIndex);
		}

		[Test]
		public void Create_InputDefinitionsAreCopied()
		{
			var factory = new SkeletonFactory();

			var original = Bone("root", -1, Vector3.Zero);

			var bones = new[] { original };

			SkeletonModel skeleton = factory.Create(bones, "root");

			Assert.AreNotSame(original, skeleton.Bones[0]);

			original.RestLocalPosition = new Vector3(99f, 0f, 0f);

			Assert.AreEqual(0f, skeleton.Bones[0].RestLocalPosition.X);
		}

		#endregion

		#region World rest computation

		[Test]
		public void RestWorld_ThreeBoneChain_MatchesHandComputed()
		{
			var factory = new SkeletonFactory();

			// Root at origin, identity rotation.
			// Spine: +Y 1 local, rotated 90° around Z.
			// Head: +X 1 local under the spine.
			//
			// Hand-computed:
			//   spine world pos = (0, 1, 0)
			//   spine world rot = Rz(90°): (x, y) -> (-y, x)
			//   head world pos  = spine pos + Rz90 * (1, 0, 0)
			//                   = (0, 1, 0) + (0, 1, 0) = (0, 2, 0)
			//   head world rot  = Rz(90°)
			Quaternion spineRotation = Quaternion.CreateFromAxisAngle(
				Vector3.UnitZ,
				MathF.PI / 2f);

			var bones = new[]
			{
				Bone("root", -1, Vector3.Zero),
				Bone("spine", 0, new Vector3(0f, 1f, 0f), spineRotation),
				Bone("head", 1, new Vector3(1f, 0f, 0f))
			};

			SkeletonModel skeleton = factory.Create(bones, "root");

			AssertVector(new Vector3(0f, 0f, 0f), skeleton.RestWorldPositions[0]);
			AssertVector(new Vector3(0f, 1f, 0f), skeleton.RestWorldPositions[1]);
			AssertVector(new Vector3(0f, 2f, 0f), skeleton.RestWorldPositions[2]);

			// Verify rotations via their action on a known vector (sign-
			// agnostic: q and -q are the same rotation).
			Vector3 rotatedSpineX = Vector3.Transform(
				Vector3.UnitX,
				skeleton.RestWorldRotations[1]);

			AssertVector(new Vector3(0f, 1f, 0f), rotatedSpineX);

			Vector3 rotatedHeadX = Vector3.Transform(
				Vector3.UnitX,
				skeleton.RestWorldRotations[2]);

			AssertVector(new Vector3(0f, 1f, 0f), rotatedHeadX);

			// Root rotation must remain identity.
			Vector3 rotatedRootX = Vector3.Transform(
				Vector3.UnitX,
				skeleton.RestWorldRotations[0]);

			AssertVector(new Vector3(1f, 0f, 0f), rotatedRootX);
		}

		[Test]
		public void RestWorld_ScaledParent_ScalesChildOffset()
		{
			var factory = new SkeletonFactory();

			var bones = new[]
			{
				Bone("root", -1, Vector3.Zero,
					restLocalScale: new Vector3(2f, 2f, 2f)),
				Bone("child", 0, new Vector3(0f, 1f, 0f))
			};

			SkeletonModel skeleton = factory.Create(bones, "root");

			AssertVector(new Vector3(0f, 0f, 0f), skeleton.RestWorldPositions[0]);
			AssertVector(new Vector3(0f, 2f, 0f), skeleton.RestWorldPositions[1]);
		}

		#endregion

		#region Queries

		[Test]
		public void IndexOf_ReturnsSortedIndexOrMinusOne()
		{
			SkeletonModel skeleton = BuildChain();

			Assert.AreEqual(0, skeleton.IndexOf("root"));
			Assert.AreEqual(1, skeleton.IndexOf("spine"));
			Assert.AreEqual(2, skeleton.IndexOf("head"));
			Assert.AreEqual(-1, skeleton.IndexOf("missing"));
			Assert.AreEqual(-1, skeleton.IndexOf(null));
		}

		[Test]
		public void Ancestors_WalksParentToRoot()
		{
			SkeletonModel skeleton = BuildChain();

			var ancestors = new List<int>();

			foreach (int ancestor in skeleton.Ancestors(2))
			{
				ancestors.Add(ancestor);
			}

			CollectionAssert.AreEqual(new[] { 1, 0 }, ancestors);

			// Root has no ancestors.
			foreach (int ancestor in skeleton.Ancestors(0))
			{
				Assert.Fail($"Root reported ancestor {ancestor}.");
			}
		}

		[Test]
		public void Descendants_WalksSubtreeInArrayOrder()
		{
			SkeletonModel skeleton = BuildChain();

			var fromRoot = new List<int>();

			foreach (int descendant in skeleton.Descendants(0))
			{
				fromRoot.Add(descendant);
			}

			CollectionAssert.AreEqual(new[] { 1, 2 }, fromRoot);

			var fromSpine = new List<int>();

			foreach (int descendant in skeleton.Descendants(1))
			{
				fromSpine.Add(descendant);
			}

			CollectionAssert.AreEqual(new[] { 2 }, fromSpine);

			// Leaf has no descendants.
			foreach (int descendant in skeleton.Descendants(2))
			{
				Assert.Fail($"Leaf reported descendant {descendant}.");
			}
		}

		[Test]
		public void Descendants_BranchedHierarchy_ReportsWholeSubtree()
		{
			var factory = new SkeletonFactory();

			var bones = new[]
			{
				Bone("root", -1, Vector3.Zero),
				Bone("left", 0, Vector3.Zero),
				Bone("right", 0, Vector3.Zero),
				Bone("leftChild", 1, Vector3.Zero)
			};

			SkeletonModel skeleton = factory.Create(bones, "root");

			int left = skeleton.IndexOf("left");
			int right = skeleton.IndexOf("right");
			int leftChild = skeleton.IndexOf("leftChild");

			Assert.IsTrue(skeleton.IsDescendantOf(leftChild, left));
			Assert.IsTrue(skeleton.IsDescendantOf(left, 0));
			Assert.IsTrue(skeleton.IsDescendantOf(right, 0));

			Assert.IsFalse(skeleton.IsDescendantOf(leftChild, right));
			Assert.IsFalse(skeleton.IsDescendantOf(left, right));
			Assert.IsFalse(skeleton.IsDescendantOf(0, left));  // root is not below left
			Assert.IsFalse(skeleton.IsDescendantOf(left, left)); // strict
		}

		[Test]
		public void HipsRestHeight_IsAbsoluteRestWorldY()
		{
			var factory = new SkeletonFactory();

			var bones = new[]
			{
				Bone("root", -1, new Vector3(0f, 0.25f, 0f)),
				Bone("hips", 0, new Vector3(0f, 0.75f, 0f))
			};

			SkeletonModel skeleton = factory.Create(bones, "root");

			Assert.AreEqual(0f, skeleton.HipsRestHeight);

			skeleton.HipsBoneId = "hips";

			Assert.AreEqual("hips", skeleton.HipsBoneId);
			Assert.AreEqual(1.0f, skeleton.HipsRestHeight, TOLERANCE);

			skeleton.HipsBoneId = null;

			Assert.IsNull(skeleton.HipsBoneId);
			Assert.AreEqual(0f, skeleton.HipsRestHeight);
		}

		[Test]
		public void HipsBoneId_UnknownId_Throws()
		{
			SkeletonModel skeleton = BuildChain();

			Assert.Throws<ArgumentException>(
				() => skeleton.HipsBoneId = "missing");
		}

		#endregion

		private static SkeletonModel BuildChain()
		{
			var factory = new SkeletonFactory();

			var bones = new[]
			{
				Bone("root", -1, Vector3.Zero),
				Bone("spine", 0, new Vector3(0f, 1f, 0f)),
				Bone("head", 1, new Vector3(0f, 1f, 0f))
			};

			return factory.Create(bones, "root");
		}

		private static void AssertVector(Vector3 expected, Vector3 actual)
		{
			Assert.AreEqual(expected.X, actual.X, TOLERANCE, "X");
			Assert.AreEqual(expected.Y, actual.Y, TOLERANCE, "Y");
			Assert.AreEqual(expected.Z, actual.Z, TOLERANCE, "Z");
		}
	}
}
