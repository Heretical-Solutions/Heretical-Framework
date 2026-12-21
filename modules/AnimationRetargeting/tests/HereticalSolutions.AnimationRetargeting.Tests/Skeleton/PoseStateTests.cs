using System;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Skeleton;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Skeleton
{
	[TestFixture]
	public class PoseStateTests
	{
		private const float TOLERANCE = 1e-5f;

		private static BoneDefinition Bone(
			string id,
			int parentIndex,
			Vector3 restLocalPosition)
		{
			return new BoneDefinition
			{
				Id = id,
				Name = id,
				ParentIndex = parentIndex,
				RestLocalPosition = restLocalPosition,
				RestLocalRotation = Quaternion.Identity,
				RestLocalScale = Vector3.One,
				Role = BoneRole.Deforming,
				RetargetEnabled = true
			};
		}

		/// <summary>
		/// root (origin) → spine (+Y 1) → head (+Y 1).
		/// </summary>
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

		[Test]
		public void EvaluateWorld_RotatedParent_ChildWorldIsHandComputed()
		{
			SkeletonModel skeleton = BuildChain();

			var pose = new PoseState(skeleton);

			pose.CaptureRestFrom(skeleton);

			// Rotate the spine 90° around Z: (x, y) -> (-y, x).
			// Hand-computed expectations:
			//   spine world pos = (0, 1, 0)
			//   head  world pos = spine pos + Rz90 * (0, 1, 0)
			//                   = (0, 1, 0) + (-1, 0, 0) = (-1, 1, 0)
			//   head  world rot = Rz(90°) (identity local under rotated parent)
			Quaternion spineRotation = Quaternion.CreateFromAxisAngle(
				Vector3.UnitZ,
				MathF.PI / 2f);

			BonePose spinePose = pose.Local[1];
			spinePose.LocalRotation = spineRotation;
			pose.SetLocal(1, spinePose);

			pose.EvaluateWorld();

			AssertVector(new Vector3(0f, 0f, 0f), pose.WorldPositions[0]);
			AssertVector(new Vector3(0f, 1f, 0f), pose.WorldPositions[1]);
			AssertVector(new Vector3(-1f, 1f, 0f), pose.WorldPositions[2]);

			// Head world rotation equals the spine rotation (its own local is
			// identity): verified via the rotation of a known vector (sign-
			// agnostic).
			Vector3 rotatedX = Vector3.Transform(
				Vector3.UnitX,
				pose.WorldRotations[2]);

			AssertVector(new Vector3(0f, 1f, 0f), rotatedX);
		}

		[Test]
		public void EvaluateWorld_RotatedScaledParent_AppliesScaleThenRotation()
		{
			SkeletonModel skeleton = BuildChain();

			var pose = new PoseState(skeleton);

			pose.CaptureRestFrom(skeleton);

			// Root: scale ×2, rotated 90° around Z.
			// Hand-computed expectations (child offsets scale by the parent's
			// composed world scale — the component-wise composition
			// convention documented on PoseState.EvaluateWorld):
			//   spine world pos   = Rz90 * (0, 1, 0) * 2 = (-2, 0, 0)
			//   spine world scale = 2
			//   head  world pos   = spine pos + Rz90 * (0, 1, 0) * 2
			//                     = (-2, 0, 0) + (-2, 0, 0) = (-4, 0, 0)
			BonePose rootPose = pose.Local[0];
			rootPose.LocalRotation = Quaternion.CreateFromAxisAngle(
				Vector3.UnitZ,
				MathF.PI / 2f);
			rootPose.LocalScale = new Vector3(2f, 2f, 2f);
			pose.SetLocal(0, rootPose);

			pose.EvaluateWorld();

			AssertVector(new Vector3(-2f, 0f, 0f), pose.WorldPositions[1]);
			AssertVector(new Vector3(-4f, 0f, 0f), pose.WorldPositions[2]);
		}

		[Test]
		public void SetLocal_MarksDirty_AndReevaluationReflectsChange()
		{
			SkeletonModel skeleton = BuildChain();

			var pose = new PoseState(skeleton);

			pose.CaptureRestFrom(skeleton);

			Assert.IsTrue(pose.IsDirty, "CaptureRestFrom must mark dirty.");

			pose.EvaluateWorld();

			Assert.IsFalse(pose.IsDirty, "EvaluateWorld must clear dirty.");
			AssertVector(new Vector3(0f, 1f, 0f), pose.WorldPositions[1]);

			// Move the root +10 in X and re-evaluate.
			BonePose rootPose = pose.Local[0];
			rootPose.LocalPosition = new Vector3(10f, 0f, 0f);
			pose.SetLocal(0, rootPose);

			Assert.IsTrue(pose.IsDirty, "SetLocal must mark dirty.");

			pose.EvaluateWorld();

			Assert.IsFalse(pose.IsDirty);
			AssertVector(new Vector3(10f, 0f, 0f), pose.WorldPositions[0]);
			AssertVector(new Vector3(10f, 1f, 0f), pose.WorldPositions[1]);
			AssertVector(new Vector3(10f, 2f, 0f), pose.WorldPositions[2]);
		}

		[Test]
		public void CaptureRestFrom_LocalMatchesModelRest()
		{
			SkeletonModel skeleton = BuildChain();

			var pose = new PoseState(skeleton);

			// Dirty the pose first so the capture is observable.
			BonePose moved = pose.Local[2];
			moved.LocalPosition = new Vector3(42f, 0f, 0f);
			pose.SetLocal(2, moved);

			pose.CaptureRestFrom(skeleton);

			for (int i = 0; i < skeleton.BoneCount; i++)
			{
				AssertVector(
					skeleton.Bones[i].RestLocalPosition,
					pose.Local[i].LocalPosition);

				Assert.AreEqual(
					1f,
					MathF.Abs(Quaternion.Dot(
						skeleton.Bones[i].RestLocalRotation,
						pose.Local[i].LocalRotation)),
					TOLERANCE,
					$"Rest rotation of bone {i}");

				AssertVector(
					skeleton.Bones[i].RestLocalScale,
					pose.Local[i].LocalScale);
			}

			// Rest local equals the model's own input, so the evaluated world
			// must match the model's rest world caches.
			pose.EvaluateWorld();

			for (int i = 0; i < skeleton.BoneCount; i++)
			{
				AssertVector(
					skeleton.RestWorldPositions[i],
					pose.WorldPositions[i]);
			}
		}

		[Test]
		public void Clone_IsDeep_AndIndependent()
		{
			SkeletonModel skeleton = BuildChain();

			var pose = new PoseState(skeleton);

			pose.CaptureRestFrom(skeleton);
			pose.EvaluateWorld();

			PoseState clone = pose.Clone();

			Assert.AreNotSame(pose.Local, clone.Local);
			Assert.AreNotSame(pose.WorldPositions, clone.WorldPositions);
			Assert.AreNotSame(pose.WorldRotations, clone.WorldRotations);

			// Clone starts identical.
			AssertVector(pose.WorldPositions[1], clone.WorldPositions[1]);
			Assert.AreEqual(pose.IsDirty, clone.IsDirty);

			// Mutating the clone must not affect the source.
			BonePose moved = clone.Local[0];
			moved.LocalPosition = new Vector3(-5f, 0f, 0f);
			clone.SetLocal(0, moved);

			clone.EvaluateWorld();

			AssertVector(new Vector3(-5f, 1f, 0f), clone.WorldPositions[1]);
			AssertVector(new Vector3(0f, 1f, 0f), pose.WorldPositions[1]);
			Assert.IsFalse(pose.IsDirty, "Source pose must stay clean.");

			// And mutating the source must not affect the clone.
			BonePose sourceMoved = pose.Local[0];
			sourceMoved.LocalPosition = new Vector3(7f, 0f, 0f);
			pose.SetLocal(0, sourceMoved);

			Assert.AreEqual(-5f, clone.Local[0].LocalPosition.X, TOLERANCE);
		}

		private static void AssertVector(Vector3 expected, Vector3 actual)
		{
			Assert.AreEqual(expected.X, actual.X, TOLERANCE, "X");
			Assert.AreEqual(expected.Y, actual.Y, TOLERANCE, "Y");
			Assert.AreEqual(expected.Z, actual.Z, TOLERANCE, "Z");
		}
	}
}
