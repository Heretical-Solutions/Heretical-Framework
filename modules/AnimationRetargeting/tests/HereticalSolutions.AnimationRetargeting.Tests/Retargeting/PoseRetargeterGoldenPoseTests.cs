using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Retargeting
{
	/// <summary>
	/// Golden-pose tests: hand-computed rigs and expected world
	/// orientations. Two-bone chains whose rest poses are known exactly,
	/// animated to known poses; the retargeted world orientations are
	/// asserted against the expected values.
	/// </summary>
	[TestFixture]
	public class PoseRetargeterGoldenPoseTests
	{
		// root (origin) → spine (+Y 1), identity rest rotations. Hips: root
		// (height 0 — degenerate; the hips translation tests use their own
		// fixtures, the auto scale guard never fires here because the hips
		// delta is zero in these poses).
		private static SkeletonModel BuildChainSource()
		{
			SkeletonModel model = RetargetTestRigs.CreateRig(
				"root",
				RetargetTestRigs.Bone(
					"root", -1, Vector3.Zero, Quaternion.Identity),
				RetargetTestRigs.Bone(
					"spine", 0, new Vector3(0f, 1f, 0f), Quaternion.Identity));

			model.HipsBoneId = "root";

			return model;
		}

		private static SkeletonModel BuildChainTarget()
		{
			SkeletonModel model = RetargetTestRigs.CreateRig(
				"pelvis",
				RetargetTestRigs.Bone(
					"pelvis", -1, Vector3.Zero, Quaternion.Identity),
				RetargetTestRigs.Bone(
					"chest", 0, new Vector3(0f, 1f, 0f), Quaternion.Identity));

			model.HipsBoneId = "pelvis";

			return model;
		}

		private static BoneMappingProfile ChainProfile()
		{
			return RetargetTestRigs.CreateProfile(
				RetargetTestRigs.Map("root", "pelvis"),
				RetargetTestRigs.Map("spine", "chest"));
		}

		[Test]
		public void RestPose_ReproducesTargetRest()
		{
			SkeletonModel source = BuildChainSource();
			SkeletonModel target = BuildChainTarget();

			PoseState sourcePose = RetargetTestRigs.RestPose(source);
			PoseState targetPose = RetargetTestRigs.RestPose(target);

			RetargetContext ctx = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, ChainProfile());

			new PoseRetargeter().RetargetFrame(ctx);

			// Identity rest deltas reproduce the rest pose exactly.
			RetargetTestRigs.AssertRotation(
				Quaternion.Identity,
				ctx.TargetWorldRotations[0],
				"Root world rotation");
			RetargetTestRigs.AssertRotation(
				Quaternion.Identity,
				ctx.TargetWorldRotations[1],
				"Spine world rotation");
			RetargetTestRigs.AssertRotation(
				Quaternion.Identity,
				targetPose.Local[0].LocalRotation,
				"Root local rotation");
			RetargetTestRigs.AssertRotation(
				Quaternion.Identity,
				targetPose.Local[1].LocalRotation,
				"Spine local rotation");
		}

		[Test]
		public void ParentYaw90_ProducesExpectedChildWorldRotation()
		{
			SkeletonModel source = BuildChainSource();
			SkeletonModel target = BuildChainTarget();

			PoseState sourcePose = RetargetTestRigs.RestPose(source);
			PoseState targetPose = RetargetTestRigs.RestPose(target);

			// Source: parent yawed 90° about Y, child additionally pitched
			// 45° about X (local). Source worlds: parent = Ry90,
			// child = Ry90 * Rx45.
			RetargetTestRigs.SetLocalRotation(
				sourcePose, source, "root", RetargetTestRigs.RotY(90f));
			RetargetTestRigs.SetLocalRotation(
				sourcePose, source, "spine", RetargetTestRigs.RotX(45f));

			RetargetContext ctx = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, ChainProfile());

			new PoseRetargeter().RetargetFrame(ctx);

			// Deltas: D_parent = Ry90, D_child = Ry90 * Rx45 * inverse(Ry90).
			// Identical rests on the target → the same worlds.
			RetargetTestRigs.AssertRotation(
				RetargetTestRigs.RotY(90f),
				ctx.TargetWorldRotations[0],
				"Root world rotation");

			Quaternion expectedChildWorld = Quaternion.Normalize(
				RetargetTestRigs.RotY(90f) * RetargetTestRigs.RotX(45f));

			RetargetTestRigs.AssertRotation(
				expectedChildWorld,
				ctx.TargetWorldRotations[1],
				"Child world rotation");

			// The child's local rotation is its world rotation re-based
			// through the retargeted parent: inverse(Ry90) * Ry90 * Rx45
			// = Rx45.
			RetargetTestRigs.AssertRotation(
				RetargetTestRigs.RotX(45f),
				targetPose.Local[1].LocalRotation,
				"Child local rotation");
		}

		[Test]
		public void APoseVsTPose_TransfersWorldDelta_NotLocalRotation()
		{
			// THE core retargeting invariant: the source's world-space delta
			// is applied to the target's rest, NOT the source's local
			// rotations. Source shoulder rest is rotated 30° about Z
			// (A-pose), target rest is straight (T-pose).

			// Source: hips(0,1,0) → shoulder(0,0.1) rest Rz(30) →
			// arm(0,0.3) identity. Target: same positions, all-identity
			// rest rotations.
			SkeletonModel source = RetargetTestRigs.CreateRig(
				"hips",
				RetargetTestRigs.Bone(
					"hips", -1, new Vector3(0f, 1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"shoulder", 0, new Vector3(0f, 0.1f, 0f),
					RetargetTestRigs.RotZ(30f)),
				RetargetTestRigs.Bone(
					"arm", 1, new Vector3(0f, 0.3f, 0f), Quaternion.Identity));

			source.HipsBoneId = "hips";

			SkeletonModel target = RetargetTestRigs.CreateRig(
				"hips",
				RetargetTestRigs.Bone(
					"hips", -1, new Vector3(0f, 1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"shoulder", 0, new Vector3(0f, 0.1f, 0f),
					Quaternion.Identity),
				RetargetTestRigs.Bone(
					"arm", 1, new Vector3(0f, 0.3f, 0f), Quaternion.Identity));

			target.HipsBoneId = "hips";

			BoneMappingProfile profile = RetargetTestRigs.CreateProfile(
				RetargetTestRigs.Map("hips", "hips"),
				RetargetTestRigs.Map("shoulder", "shoulder"),
				RetargetTestRigs.Map("arm", "arm"));

			PoseState sourcePose = RetargetTestRigs.RestPose(source);
			PoseState targetPose = RetargetTestRigs.RestPose(target);

			// The arm swings 45° forward in WORLD space: local rotation
			// relative to the A-posed shoulder is Rz(-30) * Rx(45).
			Quaternion sourceArmLocal = Quaternion.Normalize(
				RetargetTestRigs.RotZ(-30f) * RetargetTestRigs.RotX(45f));

			RetargetTestRigs.SetLocalRotation(
				sourcePose, source, "arm", sourceArmLocal);

			RetargetContext ctx = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, profile);

			new PoseRetargeter().RetargetFrame(ctx);

			// The TARGET arm world orientation must carry the source's
			// world-space delta applied to its own rest. The source arm's
			// world pose equals its rest (Rz30) pre-rotated by 45° about
			// the shared world X axis — a rotation of its +Z bone direction
			// by 45° in the shared YZ plane — so the delta is
			// D = Rx45 * Rz(-30) and the expected target world is
			// D * identity: the same world motion the source arm made, NOT
			// the source's local rotation (Rz(-30) * Rx(45)) copied over.
			Quaternion expectedWorld = Quaternion.Normalize(
				RetargetTestRigs.RotX(45f) * RetargetTestRigs.RotZ(-30f));

			RetargetTestRigs.AssertRotation(
				expectedWorld,
				ctx.TargetWorldRotations[target.IndexOf("arm")],
				"Target arm world rotation matches the source world delta");

			// Sanity: the naive local-copy result really would differ.
			Quaternion naiveLocalCopy = sourceArmLocal;

			float naiveDot = System.MathF.Abs(
				Quaternion.Dot(
					Quaternion.Normalize(naiveLocalCopy),
					Quaternion.Normalize(expectedWorld)));

			Assert.Greater(
				1f - naiveDot,
				1e-3f,
				"Fixture check: local-copy and world-delta results differ");

			// The shoulder kept its (identity) target rest world rotation:
			// the source shoulder's world pose equals its own rest (delta
			// is identity).
			RetargetTestRigs.AssertRotation(
				Quaternion.Identity,
				ctx.TargetWorldRotations[target.IndexOf("shoulder")],
				"Target shoulder world rotation");
		}

		[Test]
		public void UnmappedBone_GetsRestPose()
		{
			SkeletonModel source = BuildChainSource();

			// Target carries an extra unmapped leaf.
			SkeletonModel target = RetargetTestRigs.CreateRig(
				"pelvis",
				RetargetTestRigs.Bone(
					"pelvis", -1, Vector3.Zero, Quaternion.Identity),
				RetargetTestRigs.Bone(
					"chest", 0, new Vector3(0f, 1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"prop", 1, new Vector3(0.5f, 0f, 0f),
					RetargetTestRigs.RotZ(10f)));

			target.HipsBoneId = "pelvis";

			PoseState sourcePose = RetargetTestRigs.RestPose(source);
			PoseState targetPose = RetargetTestRigs.RestPose(target);

			RetargetTestRigs.SetLocalRotation(
				sourcePose, source, "root", RetargetTestRigs.RotY(90f));

			RetargetContext ctx = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, ChainProfile());

			new PoseRetargeter().RetargetFrame(ctx);

			int prop = target.IndexOf("prop");

			RetargetTestRigs.AssertRotation(
				RetargetTestRigs.RotZ(10f),
				targetPose.Local[prop].LocalRotation,
				"Unmapped bone keeps its rest local rotation");

			RetargetTestRigs.AssertVector(
				new Vector3(0.5f, 0f, 0f),
				targetPose.Local[prop].LocalPosition,
				"Unmapped bone keeps its rest local position");
		}

		[Test]
		public void IncludeUnmappedAsRestFalse_KeepsBaselinePose()
		{
			SkeletonModel source = BuildChainSource();

			SkeletonModel target = RetargetTestRigs.CreateRig(
				"pelvis",
				RetargetTestRigs.Bone(
					"pelvis", -1, Vector3.Zero, Quaternion.Identity),
				RetargetTestRigs.Bone(
					"chest", 0, new Vector3(0f, 1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"prop", 1, new Vector3(0.5f, 0f, 0f), Quaternion.Identity));

			target.HipsBoneId = "pelvis";

			PoseState sourcePose = RetargetTestRigs.RestPose(source);
			PoseState targetPose = RetargetTestRigs.RestPose(target);

			// A pre-existing baseline pose on the unmapped bone.
			RetargetTestRigs.SetLocalRotation(
				targetPose, target, "prop", RetargetTestRigs.RotY(33f));

			var settings = new RetargetSettings
			{
				IncludeUnmappedAsRest = false
			};

			RetargetContext ctx = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, ChainProfile(),
				settings);

			new PoseRetargeter().RetargetFrame(ctx);

			int prop = target.IndexOf("prop");

			RetargetTestRigs.AssertRotation(
				RetargetTestRigs.RotY(33f),
				targetPose.Local[prop].LocalRotation,
				"Unmapped bone keeps the frame baseline pose");
		}

		[Test]
		public void RetargetEnabledFalse_TreatsBoneAsUnmapped()
		{
			SkeletonModel source = BuildChainSource();
			SkeletonModel target = BuildChainTarget();

			// Per-bone kill switch on the mapped child.
			target.Bones[target.IndexOf("chest")].RetargetEnabled = false;

			PoseState sourcePose = RetargetTestRigs.RestPose(source);
			PoseState targetPose = RetargetTestRigs.RestPose(target);

			RetargetTestRigs.SetLocalRotation(
				sourcePose, source, "spine", RetargetTestRigs.RotX(45f));

			RetargetContext ctx = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, ChainProfile());

			new PoseRetargeter().RetargetFrame(ctx);

			int chest = target.IndexOf("chest");

			RetargetTestRigs.AssertRotation(
				Quaternion.Identity,
				targetPose.Local[chest].LocalRotation,
				"Disabled bone keeps its rest rotation despite the mapping");
		}

		[Test]
		public void NonHipsBones_KeepRestPositionAndScale()
		{
			SkeletonModel source = BuildChainSource();
			SkeletonModel target = BuildChainTarget();

			PoseState sourcePose = RetargetTestRigs.RestPose(source);
			PoseState targetPose = RetargetTestRigs.RestPose(target);

			// Move and rotate everything on the source.
			RetargetTestRigs.SetLocalRotation(
				sourcePose, source, "spine", RetargetTestRigs.RotX(45f));
			RetargetTestRigs.SetLocalPosition(
				sourcePose, source, "spine", new Vector3(1f, 2f, 3f));

			BonePose rootPose = sourcePose.Local[0];

			rootPose.LocalScale = new Vector3(2f, 2f, 2f);

			sourcePose.SetLocal(0, rootPose);

			RetargetContext ctx = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, ChainProfile());

			new PoseRetargeter().RetargetFrame(ctx);

			// Rotations transfer…
			RetargetTestRigs.AssertRotation(
				RetargetTestRigs.RotX(45f),
				targetPose.Local[1].LocalRotation,
				"Child local rotation");

			// …but position/scale stay at rest everywhere (non-hips bones
			// are rotations-only; the hips delta here is zero because the
			// root — the hips — did not translate).
			RetargetTestRigs.AssertVector(
				new Vector3(0f, 1f, 0f),
				targetPose.Local[1].LocalPosition,
				"Child local position stays at rest");
			RetargetTestRigs.AssertVector(
				Vector3.One,
				targetPose.Local[0].LocalScale,
				"Root local scale stays at rest");
			RetargetTestRigs.AssertVector(
				Vector3.One,
				targetPose.Local[1].LocalScale,
				"Child local scale stays at rest");
		}

		[Test]
		public void ChainMappingsPresent_DoNotInterfere()
		{
			SkeletonModel source = BuildChainSource();
			SkeletonModel target = BuildChainTarget();

			BoneMappingProfile profile = ChainProfile();

			// A chain fill: must be inert in the FK transfer, not an error.
			profile.ChainMappings = new[]
			{
				new ChainMapping
				{
					SourceChainBoneIds = new[] { "root", "spine" },
					TargetChainBoneIds = new[] { "pelvis", "chest" },
					IntermediateWeights = null,
					Solver = EChainSolver.Auto
				}
			};

			PoseState sourcePose = RetargetTestRigs.RestPose(source);
			PoseState targetPose = RetargetTestRigs.RestPose(target);

			RetargetTestRigs.SetLocalRotation(
				sourcePose, source, "root", RetargetTestRigs.RotY(90f));

			RetargetContext ctx = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, profile);

			Assert.DoesNotThrow(() => new PoseRetargeter().RetargetFrame(ctx));

			RetargetTestRigs.AssertRotation(
				RetargetTestRigs.RotY(90f),
				ctx.TargetWorldRotations[0],
				"Root world rotation with a chain mapping present");
		}
	}
}
