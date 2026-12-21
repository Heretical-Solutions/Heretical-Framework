using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Retargeting
{
	/// <summary>
	/// Hips translation scaling tests (§6.3): proportion model, manual
	/// override, per-axis split, and the root motion modes
	/// (Keep / InPlace / ExtractToRoot).
	/// </summary>
	/// <remarks>
	/// Fixtures: source hips rest at height 1.0, target hips rest at
	/// height 0.5, so the automatic scale is 0.5. The animated source hips
	/// translation is always (0.4, -0.2, 0.2) from rest, giving a full
	/// scaled delta of (0.2, -0.1, 0.1) at the default axis weights.
	/// </remarks>
	[TestFixture]
	public class PoseRetargeterHipsTranslationTests
	{
		private static readonly Vector3 SourceDelta =
			new Vector3(0.4f, -0.2f, 0.2f);

		// Source: hips(0,1,0) → spine(0,0.1). Hips rest height 1.0.
		private static SkeletonModel BuildSource()
		{
			SkeletonModel model = RetargetTestRigs.CreateRig(
				"hips",
				RetargetTestRigs.Bone(
					"hips", -1, new Vector3(0f, 1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"spine", 0, new Vector3(0f, 0.1f, 0f),
					Quaternion.Identity));

			model.HipsBoneId = "hips";

			return model;
		}

		// Target: hips(0,0.5,0) → spine(0,0.1). Hips rest height 0.5.
		private static SkeletonModel BuildTarget()
		{
			SkeletonModel model = RetargetTestRigs.CreateRig(
				"hips",
				RetargetTestRigs.Bone(
					"hips", -1, new Vector3(0f, 0.5f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"spine", 0, new Vector3(0f, 0.1f, 0f),
					Quaternion.Identity));

			model.HipsBoneId = "hips";

			return model;
		}

		// Target variant with a dedicated ground root above the hips:
		// root(origin) → hips(0,0.5,0) → spine(0,0.1).
		private static SkeletonModel BuildTargetWithRoot()
		{
			SkeletonModel model = RetargetTestRigs.CreateRig(
				"root",
				RetargetTestRigs.Bone(
					"root", -1, Vector3.Zero, Quaternion.Identity),
				RetargetTestRigs.Bone(
					"hips", 0, new Vector3(0f, 0.5f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"spine", 1, new Vector3(0f, 0.1f, 0f),
					Quaternion.Identity));

			model.HipsBoneId = "hips";

			return model;
		}

		private static BoneMappingProfile BuildProfile()
		{
			return RetargetTestRigs.CreateProfile(
				RetargetTestRigs.Map("hips", "hips"),
				RetargetTestRigs.Map("spine", "spine"));
		}

		private static RetargetContext Bake(
			SkeletonModel target,
			BoneMappingProfile profile,
			out PoseState targetPose)
		{
			SkeletonModel source = BuildSource();

			PoseState sourcePose = RetargetTestRigs.RestPose(source);

			RetargetTestRigs.SetLocalPosition(
				sourcePose, source, "hips",
				new Vector3(0f, 1f, 0f) + SourceDelta);

			targetPose = RetargetTestRigs.RestPose(target);

			RetargetContext ctx = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, profile);

			new PoseRetargeter().RetargetFrame(ctx);

			return ctx;
		}

		[Test]
		public void AutoScale_HalvesHipsTranslationDelta()
		{
			SkeletonModel target = BuildTarget();

			Bake(
				target, BuildProfile(), out PoseState targetPose);

			// scale = 0.5 / 1.0 = 0.5; delta (0.4,-0.2,0.2) → (0.2,-0.1,0.1)
			// on top of the rest height 0.5.
			RetargetTestRigs.AssertVector(
				new Vector3(0.2f, 0.4f, 0.1f),
				targetPose.Local[target.IndexOf("hips")].LocalPosition,
				"Hips translation delta is halved by the auto proportion scale");
		}

		[Test]
		public void OverrideHipScale_AppliesProfileValue()
		{
			SkeletonModel target = BuildTarget();

			BoneMappingProfile profile = BuildProfile();

			profile.OverrideHipScale = true;
			profile.HipTranslationScale = 2f;

			Bake(target, profile, out PoseState targetPose);

			// scale = 2: delta (0.4,-0.2,0.2) → (0.8,-0.4,0.4).
			RetargetTestRigs.AssertVector(
				new Vector3(0.8f, 0.1f, 0.4f),
				targetPose.Local[target.IndexOf("hips")].LocalPosition,
				"Hips translation uses the manual override scale");
		}

		[Test]
		public void HorizontalScaleZero_FreezesXZ()
		{
			SkeletonModel target = BuildTarget();

			BoneMappingProfile profile = BuildProfile();

			profile.RootMotion.HorizontalScale = 0f;

			Bake(target, profile, out PoseState targetPose);

			// Horizontal components frozen: only Y survives (scaled by 0.5).
			RetargetTestRigs.AssertVector(
				new Vector3(0f, 0.4f, 0f),
				targetPose.Local[target.IndexOf("hips")].LocalPosition,
				"HorizontalScale 0 freezes the ground-plane components");
		}

		[Test]
		public void VerticalScaleZero_FreezesY()
		{
			SkeletonModel target = BuildTarget();

			BoneMappingProfile profile = BuildProfile();

			profile.RootMotion.VerticalScale = 0f;

			Bake(target, profile, out PoseState targetPose);

			RetargetTestRigs.AssertVector(
				new Vector3(0.2f, 0.5f, 0.1f),
				targetPose.Local[target.IndexOf("hips")].LocalPosition,
				"VerticalScale 0 freezes the vertical component");
		}

		[Test]
		public void InPlace_StripsGroundProjectedDelta()
		{
			SkeletonModel target = BuildTarget();

			BoneMappingProfile profile = BuildProfile();

			profile.RootMotion.Mode = ERootMotionMode.InPlace;

			Bake(target, profile, out PoseState targetPose);

			// XZ stripped from the hips; the vertical delta stays.
			RetargetTestRigs.AssertVector(
				new Vector3(0f, 0.4f, 0f),
				targetPose.Local[target.IndexOf("hips")].LocalPosition,
				"InPlace removes the ground-projected hips delta");
		}

		[Test]
		public void ExtractToRoot_RootIsHips_BehavesAsKeep()
		{
			SkeletonModel target = BuildTarget();

			BoneMappingProfile profile = BuildProfile();

			profile.RootMotion.Mode = ERootMotionMode.ExtractToRoot;

			Bake(target, profile, out PoseState targetPose);

			// Root == hips: extraction composes to the full delta.
			RetargetTestRigs.AssertVector(
				new Vector3(0.2f, 0.4f, 0.1f),
				targetPose.Local[target.IndexOf("hips")].LocalPosition,
				"ExtractToRoot with root == hips behaves as Keep");
		}

		[Test]
		public void ExtractToRoot_MovesGroundDeltaToRootBone()
		{
			SkeletonModel target = BuildTargetWithRoot();

			BoneMappingProfile profile = BuildProfile();

			profile.RootMotion.Mode = ERootMotionMode.ExtractToRoot;

			RetargetContext ctx = Bake(target, profile, out PoseState targetPose);

			int root = target.IndexOf("root");
			int hips = target.IndexOf("hips");
			int spine = target.IndexOf("spine");

			// The ground-projected delta (0.2, 0, 0.1) moved onto the root.
			RetargetTestRigs.AssertVector(
				new Vector3(0.2f, 0f, 0.1f),
				targetPose.Local[root].LocalPosition,
				"Root carries the ground-projected delta");

			// The hips lost the ground delta; only the vertical part is
			// expressed in its local position relative to the moved root.
			RetargetTestRigs.AssertVector(
				new Vector3(0f, 0.4f, 0f),
				targetPose.Local[hips].LocalPosition,
				"Hips keep only the vertical delta");

			// World check: the hips end up at rest + (0, -0.1, 0) relative
			// to the moved root frame — i.e. rest world + full XZ on the
			// root + vertical on the hips.
			RetargetTestRigs.AssertVector(
				new Vector3(0.2f, 0.4f, 0.1f),
				ctx.TargetWorldPositions[hips],
				"Hips world position");

			// The spine follows the moved + vertically-shifted hips.
			RetargetTestRigs.AssertVector(
				new Vector3(0.2f, 0.5f, 0.1f),
				ctx.TargetWorldPositions[spine],
				"Spine world position follows the moved root");
		}
	}
}
