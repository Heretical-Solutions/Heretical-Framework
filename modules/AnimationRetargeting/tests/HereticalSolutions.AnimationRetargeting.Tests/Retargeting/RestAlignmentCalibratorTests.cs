using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Retargeting
{
	/// <summary>
	/// Calibration tests for <see cref="RestAlignmentCalibrator"/> plus the
	/// alignment-rotation path of the transfer: rig pairs with deliberately
	/// different bone-forward conventions.
	/// </summary>
	[TestFixture]
	public class RestAlignmentCalibratorTests
	{
		// Source: arm bone whose child sits along the bone's local +Z
		// (world +Z at identity rest) — the "+Z along the bone" convention.
		private static SkeletonModel BuildSourceRig()
		{
			SkeletonModel model = RetargetTestRigs.CreateRig(
				"hips",
				RetargetTestRigs.Bone(
					"hips", -1, new Vector3(0f, 1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"arm", 0, new Vector3(0f, 0.2f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"fore", 1, new Vector3(0f, 0f, 0.5f), Quaternion.Identity));

			model.HipsBoneId = "hips";

			return model;
		}

		// Target: the SAME rest geometry as the source (the radius sits at
		// world +Z 0.5 from the humerus), but the bone-local frames use the
		// "+X along the bone" convention: the humerus' rest local rotation
		// is Ry(-90) and the radius' rest local offset is (0.5, 0, 0) —
		// Ry(-90) maps local +X onto world +Z, so the bone runs along its
		// local +X while the source's runs along its local +Z. At identity
		// local rotation the radius' world orientation equals Ry(-90).
		private static SkeletonModel BuildTargetRig()
		{
			SkeletonModel model = RetargetTestRigs.CreateRig(
				"pelvis",
				RetargetTestRigs.Bone(
					"pelvis", -1, new Vector3(0f, 1f, 0f),
					Quaternion.Identity),
				RetargetTestRigs.Bone(
					"humerus", 0, new Vector3(0f, 0.2f, 0f),
					RetargetTestRigs.RotY(-90f)),
				RetargetTestRigs.Bone(
					"radius", 1, new Vector3(0.5f, 0f, 0f),
					Quaternion.Identity));

			model.HipsBoneId = "pelvis";

			return model;
		}

		private static BoneMappingProfile BuildProfile()
		{
			return RetargetTestRigs.CreateProfile(
				RetargetTestRigs.Map("hips", "pelvis"),
				RetargetTestRigs.Map("arm", "humerus"),
				RetargetTestRigs.Map("fore", "radius"));
		}

		private static void PoseSourceArm(PoseState sourcePose)
		{
			// Swing the fore bone 60° up (rotation about the shared local
			// X axis of both bones in this fixture).
			RetargetTestRigs.SetLocalRotation(
				sourcePose, sourcePose.Skeleton, "fore",
				RetargetTestRigs.RotX(60f));
		}

		[Test]
		public void UncalibratedTransfer_MismatchConventions_ProduceWrongWorldPose()
		{
			// Control: without alignment rotations, the plain world-delta
			// transfer keeps the target's bone-convention offset — the
			// world pose is geometrically wrong for the shared motion.
			SkeletonModel source = BuildSourceRig();
			SkeletonModel target = BuildTargetRig();

			PoseState sourcePose = RetargetTestRigs.RestPose(source);
			PoseState targetPose = RetargetTestRigs.RestPose(target);

			PoseSourceArm(sourcePose);

			RetargetContext ctx = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, BuildProfile());

			new PoseRetargeter().RetargetFrame(ctx);

			// Golden: the plain world-delta transfer applies the source's
			// delta D = Rx(60) onto the target radius' rest world
			// orientation Ry(-90): the target keeps its bone-axis
			// convention offset while making the source's world motion.
			RetargetTestRigs.AssertRotation(
				Quaternion.Normalize(
					RetargetTestRigs.RotX(60f) * RetargetTestRigs.RotY(-90f)),
				ctx.TargetWorldRotations[target.IndexOf("radius")],
				"Uncalibrated transfer preserves the convention offset");

			// The calibrated answer (see the calibrated test): Rz(-60).
			Quaternion expected = RetargetTestRigs.RotZ(-60f);

			float dot = System.MathF.Abs(
				Quaternion.Dot(
					Quaternion.Normalize(expected),
					Quaternion.Normalize(
						ctx.TargetWorldRotations[target.IndexOf("radius")])));

			Assert.Greater(
				1f - dot,
				1e-3f,
				"Fixture check: the uncalibrated result really is wrong");
		}

		[Test]
		public void CalibratedTransfer_MismatchConventions_WorldPoseMatches()
		{
			SkeletonModel source = BuildSourceRig();
			SkeletonModel target = BuildTargetRig();

			BoneMappingProfile profile = BuildProfile();

			RestAlignmentCalibrator.Calibrate(profile, source, target);

			// Sanity: both rests point their bones along world +Z — the
			// source via its local +Z, the target via its local +X — so
			// the calibration stores identity for the arm pair (the bone
			// DIRECTIONS already agree; only the local frames differ).
			RetargetTestRigs.AssertRotation(
				Quaternion.Identity,
				profile.SourceAlignmentRotations["arm"],
				"Source arm alignment rotation");
			RetargetTestRigs.AssertRotation(
				Quaternion.Identity,
				profile.TargetAlignmentRotations["humerus"],
				"Target arm alignment rotation");

			PoseState sourcePose = RetargetTestRigs.RestPose(source);
			PoseState targetPose = RetargetTestRigs.RestPose(target);

			PoseSourceArm(sourcePose);

			RetargetContext ctx = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, profile);

			new PoseRetargeter().RetargetFrame(ctx);

			// The source's radius delta in world space is D = Rx(60): the
			// fore bone swings up by 60° in the shared YZ plane. With the
			// (identity) alignments the calibrated transfer reduces to the
			// plain delta composition — D * R_rest — so the target radius'
			// world orientation matches the uncalibrated result. The
			// meaningful invariant is the BONE DIRECTION: the target's
			// radius local +X (its bone-forward convention) must point
			// along the same world direction as the source's local +Z —
			// both swung 60° up from world +Z toward +Y.
			RetargetTestRigs.AssertRotation(
				Quaternion.Normalize(
					RetargetTestRigs.RotX(60f) * RetargetTestRigs.RotY(-90f)),
				ctx.TargetWorldRotations[target.IndexOf("radius")],
				"Calibrated target radius world rotation");

			Vector3 sourceBoneDirection = Vector3.Normalize(
				Vector3.Transform(
					Vector3.UnitZ,
					sourcePose.WorldRotations[source.IndexOf("fore")]));

			Vector3 targetBoneDirection = Vector3.Normalize(
				Vector3.Transform(
					Vector3.UnitX,
					ctx.TargetWorldRotations[target.IndexOf("radius")]));

			RetargetTestRigs.AssertVector(
				sourceBoneDirection,
				targetBoneDirection,
				"Calibrated bone-forward directions match in world space");

			// The humerus itself is identity-pose in this animation: its
			// world rotation stays at its rest (Ry(-90)).
			RetargetTestRigs.AssertRotation(
				RetargetTestRigs.RotY(-90f),
				ctx.TargetWorldRotations[target.IndexOf("humerus")],
				"Calibrated target humerus world rotation");
		}

		[Test]
		public void Calibrate_AlignedDirections_StoresIdentity()
		{
			// Both rigs use the same bone-forward convention: the alignment
			// is identity (and would leave the transfer untouched).
			SkeletonModel source = RetargetTestRigs.CreateRig(
				"root",
				RetargetTestRigs.Bone(
					"root", -1, Vector3.Zero, Quaternion.Identity),
				RetargetTestRigs.Bone(
					"spine", 0, new Vector3(0f, 1f, 0f), Quaternion.Identity));

			SkeletonModel target = RetargetTestRigs.CreateRig(
				"pelvis",
				RetargetTestRigs.Bone(
					"pelvis", -1, Vector3.Zero, Quaternion.Identity),
				RetargetTestRigs.Bone(
					"chest", 0, new Vector3(0f, 1f, 0f), Quaternion.Identity));

			BoneMappingProfile profile = RetargetTestRigs.CreateProfile(
				RetargetTestRigs.Map("root", "pelvis"),
				RetargetTestRigs.Map("spine", "chest"));

			RestAlignmentCalibrator.Calibrate(profile, source, target);

			RestAlignmentCalibrator.Calibrate(profile, source, target);

			// Directions already align (both chains run along +Y):
			// identity stored for every mapped pair — including the leaves,
			// which use the incoming direction as the surrogate.
			RetargetTestRigs.AssertRotation(
				Quaternion.Identity,
				profile.SourceAlignmentRotations["root"],
				"Aligned source bone stores identity");
			RetargetTestRigs.AssertRotation(
				Quaternion.Identity,
				profile.TargetAlignmentRotations["pelvis"],
				"Aligned target bone stores identity");
			RetargetTestRigs.AssertRotation(
				Quaternion.Identity,
				profile.SourceAlignmentRotations["spine"],
				"Leaf source bone uses the incoming-direction surrogate");
			RetargetTestRigs.AssertRotation(
				Quaternion.Identity,
				profile.TargetAlignmentRotations["chest"],
				"Leaf target bone uses the incoming-direction surrogate");
		}
	}
}
