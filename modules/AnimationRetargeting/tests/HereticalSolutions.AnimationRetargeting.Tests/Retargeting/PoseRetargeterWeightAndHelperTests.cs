using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Retargeting
{
	/// <summary>
	/// Partial mapping weights and helper-follow tests: entry
	/// <see cref="BoneMappingEntry.Weight"/> slerps toward rest;
	/// <see cref="RetargetSettings.HelperFollowWeight"/> drives unmapped
	/// helper bones with their nearest mapped ancestor's local delta.
	/// </summary>
	[TestFixture]
	public class PoseRetargeterWeightAndHelperTests
	{
		// root (origin) → spine (+Y 1) → helper (+Y 1).
		private static SkeletonModel BuildChain(
			string root, string mid, string leaf)
		{
			SkeletonModel model = RetargetTestRigs.CreateRig(
				root,
				RetargetTestRigs.Bone(
					root, -1, Vector3.Zero, Quaternion.Identity),
				RetargetTestRigs.Bone(
					mid, 0, new Vector3(0f, 1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					leaf, 1, new Vector3(0f, 1f, 0f), Quaternion.Identity));

			model.HipsBoneId = root;

			return model;
		}

		[Test]
		public void WeightHalf_SlerpsHalfwayTowardRest()
		{
			SkeletonModel source = BuildChain("root", "spine", "tip");
			SkeletonModel target = BuildChain("pelvis", "chest", "tip");

			BoneMappingProfile profile = RetargetTestRigs.CreateProfile(
				RetargetTestRigs.Map("root", "pelvis"),
				RetargetTestRigs.Map("spine", "chest", 0.5f),
				RetargetTestRigs.Map("tip", "tip"));

			PoseState sourcePose = RetargetTestRigs.RestPose(source);
			PoseState targetPose = RetargetTestRigs.RestPose(target);

			RetargetTestRigs.SetLocalRotation(
				sourcePose, source, "spine", RetargetTestRigs.RotX(90f));

			RetargetContext ctx = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, profile);

			new PoseRetargeter().RetargetFrame(ctx);

			int chest = target.IndexOf("chest");

			// Full transfer would be Rx(90); weight 0.5 lands halfway
			// between that and the rest (identity): Rx(45).
			RetargetTestRigs.AssertRotation(
				RetargetTestRigs.RotX(45f),
				targetPose.Local[chest].LocalRotation,
				"Weight 0.5 slerps halfway toward the rest local rotation");
		}

		[Test]
		public void HelperFollow_InheritsNearestMappedAncestorDeltaAtWeight()
		{
			SkeletonModel source = BuildChain("root", "spine", "tip");
			SkeletonModel target = BuildChain("pelvis", "chest", "twist");

			target.Bones[target.IndexOf("twist")].Role = BoneRole.Helper;

			// The twist bone is unmapped.
			BoneMappingProfile profile = RetargetTestRigs.CreateProfile(
				RetargetTestRigs.Map("root", "pelvis"),
				RetargetTestRigs.Map("spine", "chest"));

			PoseState sourcePose = RetargetTestRigs.RestPose(source);
			PoseState targetPose = RetargetTestRigs.RestPose(target);

			RetargetTestRigs.SetLocalRotation(
				sourcePose, source, "spine", RetargetTestRigs.RotX(60f));

			var settings = new RetargetSettings
			{
				HelperFollowWeight = 0.5f
			};

			RetargetContext ctx = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, profile, settings);

			new PoseRetargeter().RetargetFrame(ctx);

			int twist = target.IndexOf("twist");

			// Ancestor local delta = Rx(60); slerp-split at 0.5 → Rx(30).
			RetargetTestRigs.AssertRotation(
				RetargetTestRigs.RotX(30f),
				targetPose.Local[twist].LocalRotation,
				"Helper bone follows the nearest mapped ancestor's delta at half weight");
		}

		[Test]
		public void HelperFollow_WeightZero_KeepsRest()
		{
			SkeletonModel source = BuildChain("root", "spine", "tip");
			SkeletonModel target = BuildChain("pelvis", "chest", "twist");

			target.Bones[target.IndexOf("twist")].Role = BoneRole.Helper;

			BoneMappingProfile profile = RetargetTestRigs.CreateProfile(
				RetargetTestRigs.Map("root", "pelvis"),
				RetargetTestRigs.Map("spine", "chest"));

			PoseState sourcePose = RetargetTestRigs.RestPose(source);
			PoseState targetPose = RetargetTestRigs.RestPose(target);

			RetargetTestRigs.SetLocalRotation(
				sourcePose, source, "spine", RetargetTestRigs.RotX(60f));

			// HelperFollowWeight defaults to 0 — off.
			RetargetContext ctx = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, profile);

			new PoseRetargeter().RetargetFrame(ctx);

			int twist = target.IndexOf("twist");

			RetargetTestRigs.AssertRotation(
				Quaternion.Identity,
				targetPose.Local[twist].LocalRotation,
				"Helper bone stays at rest when the follow weight is 0");
		}

		[Test]
		public void HelperFollow_NonHelperBone_StaysAtRest()
		{
			SkeletonModel source = BuildChain("root", "spine", "tip");
			SkeletonModel target = BuildChain("pelvis", "chest", "tip");

			// The leaf is a deforming bone, not a helper: the follow weight
			// must not touch it.
			BoneMappingProfile profile = RetargetTestRigs.CreateProfile(
				RetargetTestRigs.Map("root", "pelvis"),
				RetargetTestRigs.Map("spine", "chest"));

			PoseState sourcePose = RetargetTestRigs.RestPose(source);
			PoseState targetPose = RetargetTestRigs.RestPose(target);

			RetargetTestRigs.SetLocalRotation(
				sourcePose, source, "spine", RetargetTestRigs.RotX(60f));

			var settings = new RetargetSettings
			{
				HelperFollowWeight = 1f
			};

			RetargetContext ctx = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, profile, settings);

			new PoseRetargeter().RetargetFrame(ctx);

			int tip = target.IndexOf("tip");

			RetargetTestRigs.AssertRotation(
				Quaternion.Identity,
				targetPose.Local[tip].LocalRotation,
				"Non-helper unmapped bone stays at rest");
		}

		[Test]
		public void HelperFollow_NoMappedAncestor_StaysAtRest()
		{
			SkeletonModel source = BuildChain("root", "spine", "tip");

			// Helper hangs off an UNMAPPED mid bone: no mapped ancestor.
			SkeletonModel target = BuildChain("pelvis", "chest", "twist");

			target.Bones[target.IndexOf("twist")].Role = BoneRole.Helper;

			BoneMappingProfile profile = RetargetTestRigs.CreateProfile(
				RetargetTestRigs.Map("root", "pelvis"));

			PoseState sourcePose = RetargetTestRigs.RestPose(source);
			PoseState targetPose = RetargetTestRigs.RestPose(target);

			RetargetTestRigs.SetLocalRotation(
				sourcePose, source, "spine", RetargetTestRigs.RotX(60f));

			var settings = new RetargetSettings
			{
				HelperFollowWeight = 1f
			};

			RetargetContext ctx = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, profile, settings);

			new PoseRetargeter().RetargetFrame(ctx);

			int twist = target.IndexOf("twist");

			RetargetTestRigs.AssertRotation(
				Quaternion.Identity,
				targetPose.Local[twist].LocalRotation,
				"Helper without a mapped ancestor stays at rest");
		}
	}
}
