using System;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Locators;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.AnimationRetargeting.Tests.Retargeting;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Locators
{
	/// <summary>
	/// <see cref="PoseDrivenLocatorResolver"/> evaluation: bone-attached
	/// offset correctness (hand-computed), static locators, the dynamic
	/// provider winning over every other path, the dynamic-without-data
	/// exception, the unknown-bone exception, and whole-track baking.
	/// </summary>
	/// <remarks>
	/// The fixture rig is a straight chain with identity rest rotations:
	/// root (origin) → shoulder (0,1,0) → hand (1,1,0). All expectations
	/// are hand-computed from those rest transforms.
	/// </remarks>
	[TestFixture]
	public class LocatorResolverTests
	{
		private static SkeletonModel BuildChain()
		{
			return RetargetTestRigs.CreateRig(
				"root",
				RetargetTestRigs.Bone(
					"root", -1, Vector3.Zero, Quaternion.Identity),
				RetargetTestRigs.Bone(
					"shoulder", 0, new Vector3(0f, 1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"hand", 1, new Vector3(1f, 0f, 0f), Quaternion.Identity));
		}

		[Test]
		public void BoneAttachedLocator_ResolvesWorldTransformFromRestPose()
		{
			SkeletonModel skeleton = BuildChain();

			PoseState pose = RetargetTestRigs.RestPose(skeleton);

			// RotZ(90) maps (x,y) → (−y, x).
			var def = new LocatorDefinition
			{
				Id = "grip",
				BoneId = "hand",
				LocalOffset = new Vector3(0.5f, 0.25f, 0f),
				LocalRotationOffset = RetargetTestRigs.RotZ(90f)
			};

			var resolver = new PoseDrivenLocatorResolver();

			resolver.Evaluate(
				def, skeleton, pose, 0,
				out Vector3 position,
				out Quaternion rotation);

			// world = boneWorld * offset: the position offset rides the
			// bone's world rotation (identity here) — the locator's own
			// rotation offset applies to the locator's ROTATION only.
			// Hand world (1,1,0) + (0.5, 0.25, 0).
			RetargetTestRigs.AssertVector(
				new Vector3(1.5f, 1.25f, 0f),
				position,
				"bone-attached locator position");

			RetargetTestRigs.AssertRotation(
				RetargetTestRigs.RotZ(90f),
				rotation,
				"bone-attached locator rotation");
		}

		[Test]
		public void BoneAttachedLocator_RidesParentRotations()
		{
			SkeletonModel skeleton = BuildChain();

			PoseState pose = RetargetTestRigs.RestPose(skeleton);

			RetargetTestRigs.SetLocalRotation(
				pose, skeleton, "shoulder", RetargetTestRigs.RotZ(90f));

			var def = new LocatorDefinition
			{
				Id = "grip",
				BoneId = "hand",
				LocalOffset = new Vector3(0.5f, 0.25f, 0f),
				LocalRotationOffset = RetargetTestRigs.RotZ(90f)
			};

			var resolver = new PoseDrivenLocatorResolver();

			resolver.Evaluate(
				def, skeleton, pose, 0,
				out Vector3 position,
				out Quaternion rotation);

			// Shoulder rotated RotZ(90): hand world = (0,1,0) +
			// RotZ(90)·(1,0,0) = (0,2,0); hand world rot = RotZ(90).
			// Locator: (0,2,0) + RotZ(90)·(0.5,0.25,0) = (−0.25, 2.5, 0);
			// rotation RotZ(90)·RotZ(90) = RotZ(180).
			RetargetTestRigs.AssertVector(
				new Vector3(-0.25f, 2.5f, 0f),
				position,
				"bone-attached locator rides the parent's rotation");

			RetargetTestRigs.AssertRotation(
				RetargetTestRigs.RotZ(180f),
				rotation,
				"bone-attached locator composes parent rotation and offset");
		}

		[Test]
		public void StaticLocator_ResolvesToWorldTrsDirectly()
		{
			SkeletonModel skeleton = BuildChain();

			PoseState pose = RetargetTestRigs.RestPose(skeleton);

			var def = new LocatorDefinition
			{
				Id = "belt",
				BoneId = null,
				LocalOffset = new Vector3(1f, 2f, 3f),
				LocalRotationOffset = RetargetTestRigs.RotY(45f)
			};

			var resolver = new PoseDrivenLocatorResolver();

			resolver.Evaluate(
				def, skeleton, pose, 0,
				out Vector3 position,
				out Quaternion rotation);

			RetargetTestRigs.AssertVector(
				new Vector3(1f, 2f, 3f),
				position,
				"static locator: the offset IS the world position");

			RetargetTestRigs.AssertRotation(
				RetargetTestRigs.RotY(45f),
				rotation,
				"static locator: the offset rotation IS the world rotation");
		}

		[Test]
		public void DynamicProvider_WinsOverBoneAndStaticEvaluation()
		{
			SkeletonModel skeleton = BuildChain();

			PoseState pose = RetargetTestRigs.RestPose(skeleton);

			var boneAttached = new LocatorDefinition
			{
				Id = "grip",
				BoneId = "hand",
				LocalOffset = new Vector3(0.5f, 0.25f, 0f),
				LocalRotationOffset = RetargetTestRigs.RotZ(90f)
			};

			var boneStatic = new LocatorDefinition
			{
				Id = "belt",
				BoneId = null,
				LocalOffset = new Vector3(1f, 2f, 3f),
				LocalRotationOffset = Quaternion.Identity
			};

			var resolver = new PoseDrivenLocatorResolver();

			var overrideValue = (new Vector3(9f, 9f, 9f),
				RetargetTestRigs.RotX(30f));

			resolver.DynamicLocatorTrackProvider = (id, frame) =>
				id == "grip" || id == "belt"
					? overrideValue
					: ((Vector3, Quaternion)?)null;

			resolver.Evaluate(
				boneAttached, skeleton, pose, 0,
				out Vector3 bonePosition,
				out Quaternion boneRotation);

			resolver.Evaluate(
				boneStatic, skeleton, pose, 0,
				out Vector3 staticPosition,
				out Quaternion staticRotation);

			RetargetTestRigs.AssertVector(
				overrideValue.Item1,
				bonePosition,
				"the provider wins over bone-attached evaluation (position)");

			RetargetTestRigs.AssertRotation(
				overrideValue.Item2,
				boneRotation,
				"the provider wins over bone-attached evaluation (rotation)");

			RetargetTestRigs.AssertVector(
				overrideValue.Item1,
				staticPosition,
				"the provider wins over static evaluation (position)");
		}

		[Test]
		public void DynamicLocator_WithoutProviderData_Throws()
		{
			SkeletonModel skeleton = BuildChain();

			PoseState pose = RetargetTestRigs.RestPose(skeleton);

			var def = new LocatorDefinition
			{
				Id = "weapon",
				BoneId = null,
				IsDynamic = true
			};

			var resolver = new PoseDrivenLocatorResolver();

			InvalidOperationException exception =
				Assert.Throws<InvalidOperationException>(
					() => resolver.Evaluate(
						def, skeleton, pose, 0,
						out Vector3 _, out Quaternion _));

			StringAssert.Contains("DynamicLocatorTrackProvider",
				exception.Message,
				"the exception must guide the host to the provider seam");
		}

		[Test]
		public void UnknownBone_Throws()
		{
			SkeletonModel skeleton = BuildChain();

			PoseState pose = RetargetTestRigs.RestPose(skeleton);

			var def = new LocatorDefinition
			{
				Id = "grip",
				BoneId = "nosuchbone",
				LocalOffset = Vector3.Zero,
				LocalRotationOffset = Quaternion.Identity
			};

			var resolver = new PoseDrivenLocatorResolver();

			InvalidOperationException exception =
				Assert.Throws<InvalidOperationException>(
					() => resolver.Evaluate(
						def, skeleton, pose, 0,
						out Vector3 _, out Quaternion _));

			StringAssert.Contains("nosuchbone",
				exception.Message,
				"the exception must name the unresolved bone");
		}

		[Test]
		public void Bake_BoneAttached_ProducesPerFrameWorldTrack()
		{
			SkeletonModel skeleton = BuildChain();

			BonePose[] rest = RetargetTestRigs.RestPose(skeleton).Local;

			int hand = skeleton.IndexOf("hand");

			// 4 frames @ 30 fps: the hand's local position slides +X by
			// 0.25 per frame (parents stay at rest, so local == world
			// delta directly).
			var frames = new BonePose[4][];

			for (int f = 0; f < 4; f++)
			{
				var row = new BonePose[skeleton.BoneCount];

				Array.Copy(rest, row, skeleton.BoneCount);

				row[hand].LocalPosition =
					new Vector3(1f + 0.25f * f, 0f, 0f);

				frames[f] = row;
			}

			var track = new SampledTrack
			{
				FrameRate = 30f,
				Duration = 3f / 30f,
				Frames = frames
			};

			var def = new LocatorDefinition
			{
				Id = "grip",
				BoneId = "hand",
				LocalOffset = new Vector3(0f, 0.5f, 0f),
				LocalRotationOffset = Quaternion.Identity
			};

			var resolver = new PoseDrivenLocatorResolver();

			LocatorTrack baked = resolver.Bake(def, skeleton, track);

			Assert.AreEqual("grip", baked.LocatorId);

			Assert.AreEqual(30f, baked.FrameRate,
				RetargetTestRigs.TOLERANCE);

			Assert.AreEqual(4, baked.Positions.Length);

			for (int f = 0; f < 4; f++)
			{
				// Hand world = (1 + 0.25f, 1, 0); locator +0.5 up.
				RetargetTestRigs.AssertVector(
					new Vector3(1f + 0.25f * f, 1.5f, 0f),
					baked.Positions[f],
					$"baked locator position, frame {f}");

				RetargetTestRigs.AssertRotation(
					Quaternion.Identity,
					baked.Rotations[f],
					$"baked locator rotation, frame {f}");
			}
		}

		[Test]
		public void Bake_Static_FillsConstantTrack()
		{
			SkeletonModel skeleton = BuildChain();

			BonePose[] rest = RetargetTestRigs.RestPose(skeleton).Local;

			var frames = new BonePose[3][];

			for (int f = 0; f < 3; f++)
			{
				var row = new BonePose[skeleton.BoneCount];

				Array.Copy(rest, row, skeleton.BoneCount);

				frames[f] = row;
			}

			var track = new SampledTrack
			{
				FrameRate = 30f,
				Duration = 2f / 30f,
				Frames = frames
			};

			var def = new LocatorDefinition
			{
				Id = "belt",
				BoneId = null,
				LocalOffset = new Vector3(1f, 2f, 3f),
				LocalRotationOffset = RetargetTestRigs.RotY(45f)
			};

			var resolver = new PoseDrivenLocatorResolver();

			LocatorTrack baked = resolver.Bake(def, skeleton, track);

			Assert.AreEqual(3, baked.Positions.Length);

			for (int f = 0; f < 3; f++)
			{
				RetargetTestRigs.AssertVector(
					new Vector3(1f, 2f, 3f),
					baked.Positions[f],
					$"static bake is constant, frame {f}");

				RetargetTestRigs.AssertRotation(
					RetargetTestRigs.RotY(45f),
					baked.Rotations[f],
					$"static bake is constant (rotation), frame {f}");
			}
		}

		[Test]
		public void Bake_Dynamic_WithoutProviderData_Throws()
		{
			SkeletonModel skeleton = BuildChain();

			BonePose[] rest = RetargetTestRigs.RestPose(skeleton).Local;

			var track = new SampledTrack
			{
				FrameRate = 30f,
				Duration = 0f,
				Frames = new[] { rest }
			};

			var def = new LocatorDefinition
			{
				Id = "weapon",
				BoneId = null,
				IsDynamic = true
			};

			var resolver = new PoseDrivenLocatorResolver();

			Assert.Throws<InvalidOperationException>(
				() => resolver.Bake(def, skeleton, track));
		}
	}
}
