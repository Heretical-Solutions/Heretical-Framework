using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Passes;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.AnimationRetargeting.Tests.Retargeting;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Passes
{
	/// <summary>
	/// <see cref="FkTransferPass"/> equivalence: the pipeline-wrapped pass
	/// produces the same target pose as the direct
	/// <see cref="PoseRetargeter.RetargetFrame"/> call on the same
	/// fixture.
	/// </summary>
	[TestFixture]
	public class FkTransferPassTests
	{
		// Source: root (origin) → spine (+Y 1). Target: pelvis → chest.
		// Both identity-rested; the source spine is pitched 30° about X.
		private static SkeletonModel BuildSource()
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

		private static SkeletonModel BuildTarget()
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

		private static BoneMappingProfile BuildProfile()
		{
			return RetargetTestRigs.CreateProfile(
				RetargetTestRigs.Map("root", "pelvis"),
				RetargetTestRigs.Map("spine", "chest"));
		}

		[Test]
		public void Apply_ProducesSamePoseAsDirectRetargetFrame()
		{
			SkeletonModel source = BuildSource();
			SkeletonModel target = BuildTarget();

			var profile = BuildProfile();

			// The animated source pose: spine pitched 30° about X.
			PoseState directSourcePose = RetargetTestRigs.RestPose(source);
			PoseState passSourcePose = RetargetTestRigs.RestPose(source);

			RetargetTestRigs.SetLocalRotation(
				directSourcePose, source, "spine", RetargetTestRigs.RotX(30f));
			RetargetTestRigs.SetLocalRotation(
				passSourcePose, source, "spine", RetargetTestRigs.RotX(30f));

			PoseState directTargetPose = RetargetTestRigs.RestPose(target);
			PoseState passTargetPose = RetargetTestRigs.RestPose(target);

			RetargetContext directContext = RetargetTestRigs.CreateContext(
				source, directSourcePose, target, directTargetPose, profile);

			RetargetContext passContext = RetargetTestRigs.CreateContext(
				source, passSourcePose, target, passTargetPose, profile);

			// Direct retargeter call.
			new PoseRetargeter().RetargetFrame(directContext);

			// Pipeline-wrapped pass.
			var pass = new FkTransferPass();

			pass.Apply(new PassContext(passContext, null));

			for (int i = 0; i < target.BoneCount; i++)
			{
				RetargetTestRigs.AssertRotation(
					directTargetPose.Local[i].LocalRotation,
					passTargetPose.Local[i].LocalRotation,
					$"Local rotation of '{target.Bones[i].Id}'");

				RetargetTestRigs.AssertVector(
					directTargetPose.Local[i].LocalPosition,
					passTargetPose.Local[i].LocalPosition,
					$"Local position of '{target.Bones[i].Id}'");

				RetargetTestRigs.AssertVector(
					directTargetPose.Local[i].LocalScale,
					passTargetPose.Local[i].LocalScale,
					$"Local scale of '{target.Bones[i].Id}'");
			}
		}

		[Test]
		public void Apply_BothTransfersDisabled_LeavesPoseUntouched()
		{
			SkeletonModel source = BuildSource();
			SkeletonModel target = BuildTarget();

			PoseState sourcePose = RetargetTestRigs.RestPose(source);
			PoseState targetPose = RetargetTestRigs.RestPose(target);

			RetargetTestRigs.SetLocalRotation(
				sourcePose, source, "spine", RetargetTestRigs.RotX(30f));

			RetargetContext ctx = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, BuildProfile());

			var pass = new FkTransferPass();

			pass.Config.TransferRotations = false;
			pass.Config.TransferHipsTranslation = false;

			pass.Apply(new PassContext(ctx, null));

			// The target pose keeps its frame baseline (the rest pose).
			for (int i = 0; i < target.BoneCount; i++)
			{
				RetargetTestRigs.AssertRotation(
					target.Bones[i].RestLocalRotation,
					targetPose.Local[i].LocalRotation,
					$"Local rotation of '{target.Bones[i].Id}'");
			}
		}
	}
}
