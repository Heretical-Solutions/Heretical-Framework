using System;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Skeleton;
using HereticalSolutions.Ozz.Runtime;

using NUnit.Framework;

namespace HereticalSolutions.CharacterAnimation.Tests
{
	/// <summary>
	/// Headless tests for the Ozz skeleton bridge's pure-managed core
	/// (<see cref="OzzSkeletonBridge.FromJoints"/>): the joint-to-skeleton
	/// conversion, the rest-world derivation, and the joint↔bone index mapping.
	/// No native ozz library is required.
	/// </summary>
	[TestFixture]
	public sealed class OzzSkeletonBridgeTests
	{
		[Test]
		public void FromJoints_BuildsSkeletonModelWithRestWorlds()
		{
			OzzSkeletonBridge bridge = TestSkeletons.CreateLegSkeleton();

			SkeletonModel skeleton = bridge.Skeleton;

			Assert.That(skeleton, Is.Not.Null);
			Assert.That(skeleton.BoneCount, Is.EqualTo(4));
			Assert.That(bridge.JointCount, Is.EqualTo(4));
			Assert.That(skeleton.RootBoneId, Is.EqualTo("hip"));

			int hip = skeleton.IndexOf("hip");
			int thigh = skeleton.IndexOf("thigh");
			int shin = skeleton.IndexOf("shin");
			int foot = skeleton.IndexOf("foot");

			Assert.That(hip, Is.GreaterThanOrEqualTo(0));
			Assert.That(thigh, Is.GreaterThanOrEqualTo(0));
			Assert.That(shin, Is.GreaterThanOrEqualTo(0));
			Assert.That(foot, Is.GreaterThanOrEqualTo(0));

			AssertRestWorld(skeleton.RestWorldPositions[hip], 0f, 1f, 0f);
			AssertRestWorld(skeleton.RestWorldPositions[thigh], 0f, 0.5f, 0f);
			AssertRestWorld(skeleton.RestWorldPositions[shin], 0f, 0f, 0f);
			AssertRestWorld(skeleton.RestWorldPositions[foot], 0f, -0.2f, 0f);
		}

		[Test]
		public void FromJoints_JointBoneMappingRoundTrips()
		{
			OzzSkeletonBridge bridge = TestSkeletons.CreateLegSkeleton();

			SkeletonModel skeleton = bridge.Skeleton;

			for (int joint = 0; joint < bridge.JointCount; joint++)
			{
				int bone = bridge.ToBoneIndex(joint);

				Assert.That(bone, Is.InRange(0, skeleton.BoneCount - 1));

				Assert.That(bridge.ToJointIndex(bone), Is.EqualTo(joint));

				Assert.That(bridge.JointName(joint), Is.EqualTo(skeleton.Bones[bone].Id));
			}
		}

		[Test]
		public void FromJoints_ParentChildStructureIsPreserved()
		{
			OzzSkeletonBridge bridge = TestSkeletons.CreateLegSkeleton();

			SkeletonModel skeleton = bridge.Skeleton;

			int hip = skeleton.IndexOf("hip");
			int thigh = skeleton.IndexOf("thigh");
			int shin = skeleton.IndexOf("shin");
			int foot = skeleton.IndexOf("foot");

			Assert.That(skeleton.Bones[thigh].ParentIndex, Is.EqualTo(hip));
			Assert.That(skeleton.Bones[shin].ParentIndex, Is.EqualTo(thigh));
			Assert.That(skeleton.Bones[foot].ParentIndex, Is.EqualTo(shin));
			Assert.That(skeleton.Bones[hip].ParentIndex, Is.EqualTo(-1));
		}

		[Test]
		public void FromJoints_EmptyName_FallsBackToIndexedId()
		{
			string[] names = { "root", "", "leaf" };
			int[] parents = { -1, 0, 1 };
			var rests = new OzzC.ozzc_Transform[3];

			for (int i = 0; i < 3; i++)
			{
				rests[i] = new OzzC.ozzc_Transform
				{
					rotation = new OzzC.ozzc_Quaternion { w = 1f },
					scale = new OzzC.ozzc_Float3 { x = 1f, y = 1f, z = 1f }
				};
			}

			OzzSkeletonBridge bridge = OzzSkeletonBridge.FromJoints(names, parents, rests);

			Assert.That(bridge.Skeleton.IndexOf("joint1"), Is.GreaterThanOrEqualTo(0));
			Assert.That(bridge.JointName(1), Is.EqualTo("joint1"));
		}

		[Test]
		public void FromJoints_NullArray_Throws()
		{
			Assert.That(
				() => OzzSkeletonBridge.FromJoints(null, new int[0], null),
				Throws.TypeOf<ArgumentNullException>());

			Assert.That(
				() => OzzSkeletonBridge.FromJoints(new string[0], null, null),
				Throws.TypeOf<ArgumentNullException>());

			Assert.That(
				() => OzzSkeletonBridge.FromJoints(new string[0], new int[0], null),
				Throws.TypeOf<ArgumentNullException>());
		}

		[Test]
		public void FromJoints_MismatchedLengths_Throws()
		{
			Assert.That(
				() => OzzSkeletonBridge.FromJoints(
					new[] { "a", "b" },
					new[] { -1, 0 },
					new OzzC.ozzc_Transform[1]),
				Throws.TypeOf<ArgumentException>());
		}

		[Test]
		public void FromJoints_NoRoot_Throws()
		{
			Assert.That(
				() => OzzSkeletonBridge.FromJoints(
					new[] { "a", "b" },
					new[] { 1, 0 },
					new OzzC.ozzc_Transform[2]),
				Throws.TypeOf<InvalidOperationException>());
		}

		[Test]
		public void FromSkeleton_InvalidHandle_Throws()
		{
			Assert.That(
				() => OzzSkeletonBridge.FromSkeleton(default(OzzSkeletonHandle)),
				Throws.TypeOf<ArgumentException>());
		}

		private static void AssertRestWorld(Vector3 actual, float x, float y, float z)
		{
			Assert.That(actual.X, Is.EqualTo(x).Within(1e-4f));
			Assert.That(actual.Y, Is.EqualTo(y).Within(1e-4f));
			Assert.That(actual.Z, Is.EqualTo(z).Within(1e-4f));
		}
	}
}