using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Locators;
using HereticalSolutions.AnimationRetargeting.Passes;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.IK.DI;

using HereticalSolutions.Math;

using HereticalSolutions.AnimationRetargeting.Tests.Retargeting;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Passes
{
	/// <summary>
	/// <see cref="GripAlignmentPass"/> — a dynamic weapon (provider-supplied
	/// stock/grip/fore-grip) is rigidly aligned stock→shoulder pocket, and
	/// both hands land on the adjusted grips via IK arm chains. The
	/// weapon is rotated (stock rotation RotY(90)), so the two-basis
	/// alignment (forward + up) is exercised, not just translation.
	/// ShoulderAssist is asserted to change the shoulder bone's local
	/// rotation and shrink the residual when reach is short.
	/// </summary>
	/// <remarks>
	/// Fixture (all hand-computed): target root (origin) → chest (0,1.4,0);
	/// right clavicle (0.15,1.5,0) → upper arm (0.55,1.5,0) → lower arm
	/// (0.8,1.5,0) → hand (1.05,1.5,0) (links 0.25 + 0.25); the left side
	/// has the same arm (upper arm (−0.55,1.5,0) → hand (−1.05,1.5,0)) but
	/// its clavicle sits at (−1.0,1.5,0) — a long shoulder lever, so the
	/// ShoulderAssist nudge produces a visible residual change. The
	/// shoulder pocket locator rides the chest at (0.1,1.5,0.05). The
	/// weapon's raw pose: stock at (0.5,1.2,0.3) rotated RotY(90);
	/// grip/fore-grip at weapon-local offsets (0.15,−0.05,0.1) /
	/// (−0.35,−0.03,0.15). The alignment rotation is RotY(−90), so the
	/// adjusted grip worlds are the pocket position plus the local
	/// offsets: grip' (0.25,1.45,0.15), fore-grip' (−0.25,1.47,0.2) — both
	/// in reach. The run is a single frame at t=0 inside window [0,1]
	/// (full envelope).
	/// </remarks>
	[TestFixture]
	public class GripAlignmentPassTests
	{
		// IK landing: the two-bone solver converges to its 1 mm tolerance.
		private const float LANDING_TOLERANCE = 2e-3f;

		private static readonly Vector3 PocketPosition =
			new Vector3(0.1f, 1.5f, 0.05f);

		private static readonly Vector3 StockRawPosition =
			new Vector3(0.5f, 1.2f, 0.3f);

		// Reachable weapon: adjusted grip' = pocket + local offset.
		private static readonly Vector3 GripLocal =
			new Vector3(0.15f, -0.05f, 0.1f);

		private static readonly Vector3 ForeGripLocal =
			new Vector3(-0.35f, -0.03f, 0.15f);

		private static readonly Vector3 AdjustedGrip =
			PocketPosition + GripLocal;      // (0.25, 1.45, 0.15)

		private static readonly Vector3 AdjustedForeGrip =
			PocketPosition + ForeGripLocal;  // (−0.25, 1.47, 0.2)

		// Unreachable weapon (ShoulderAssist scenario): the fore-grip sits
		// 0.92 from the left upper arm — past the 0.5 reach.
		private static readonly Vector3 FarForeGripLocal =
			new Vector3(-1.5f, -0.03f, 0.3f);

		private static SkeletonModel BuildSource()
		{
			SkeletonModel model = RetargetTestRigs.CreateRig(
				"srcRoot",
				RetargetTestRigs.Bone(
					"srcRoot", -1, Vector3.Zero, Quaternion.Identity));

			model.HipsBoneId = "srcRoot";

			return model;
		}

		private static SkeletonModel BuildTarget()
		{
			SkeletonModel model = RetargetTestRigs.CreateRig(
				"root",
				RetargetTestRigs.Bone(
					"root", -1, Vector3.Zero, Quaternion.Identity),
				RetargetTestRigs.Bone(
					"chest", 0, new Vector3(0f, 1.4f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"clavR", 1, new Vector3(0.15f, 0.1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"uarmR", 2, new Vector3(0.4f, 0f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"larmR", 3, new Vector3(0.25f, 0f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"handR", 4, new Vector3(0.25f, 0f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"clavL", 1, new Vector3(-1.0f, 0.1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"uarmL", 6, new Vector3(0.45f, 0f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"larmL", 7, new Vector3(-0.25f, 0f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"handL", 8, new Vector3(-0.25f, 0f, 0f), Quaternion.Identity));

			model.HipsBoneId = "root";

			return model;
		}

		private static LocatorSet BuildLocators()
		{
			return new LocatorSet
			{
				Name = "weapon",
				Definitions = new[]
				{
					new LocatorDefinition
					{
						Id = "pocket",
						BoneId = "chest",
						LocalOffset = PocketPosition
							- new Vector3(0f, 1.4f, 0f),
						LocalRotationOffset = Quaternion.Identity
					},
					new LocatorDefinition
					{
						Id = "stock",
						BoneId = null,
						IsDynamic = true
					},
					new LocatorDefinition
					{
						Id = "grip",
						BoneId = null,
						IsDynamic = true
					},
					new LocatorDefinition
					{
						Id = "foregrip",
						BoneId = null,
						IsDynamic = true
					}
				}
			};
		}

		// The raw weapon pose: stock rotated RotY(90), so a weapon-local
		// offset (x,y,z) sits at stock + (z,y,−x) in world.
		private static Dictionary<string, (Vector3, Quaternion)> BuildWeapon(
			Vector3 foreGripLocal)
		{
			Quaternion stockRawRotation = RetargetTestRigs.RotY(90f);

			return new Dictionary<string, (Vector3, Quaternion)>
			{
				["stock"] = (StockRawPosition, stockRawRotation),
				["grip"] = (
					StockRawPosition
						+ Vector3.Transform(GripLocal, stockRawRotation),
					stockRawRotation),
				["foregrip"] = (
					StockRawPosition
						+ Vector3.Transform(foreGripLocal, stockRawRotation),
					stockRawRotation)
			};
		}

		private struct Run
		{
			public PoseState TargetPose;

			public RetargetContext Context;

			public PassContext PassContext;

			public PassMetrics Metrics;
		}

		private static Run RunGrip(
			Vector3 foreGripLocal,
			float shoulderAssist,
			bool alignLeftHand = true)
		{
			SkeletonModel source = BuildSource();
			SkeletonModel target = BuildTarget();

			PoseState sourcePose = RetargetTestRigs.RestPose(source);
			PoseState targetPose = RetargetTestRigs.RestPose(target);

			RetargetContext retarget = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose,
				RetargetTestRigs.CreateProfile());

			var passContext = new PassContext(
				retarget, new DefaultIKSolverFactory());

			var pipeline = new PassPipeline(passContext);

			pipeline.Add(new FkTransferPass());

			var grip = new GripAlignmentPass();

			grip.Config.Locators = BuildLocators();
			grip.Config.StockLocatorId = "stock";
			grip.Config.GripLocatorId = "grip";
			grip.Config.ForeGripLocatorId = "foregrip";
			grip.Config.ShoulderPocketLocatorId = "pocket";
			grip.Config.RightArmChainBoneIds =
				new[] { "uarmR", "larmR", "handR" };
			grip.Config.LeftArmChainBoneIds =
				new[] { "uarmL", "larmL", "handL" };
			grip.Config.AlignLeftHand = alignLeftHand;
			grip.Config.ShoulderAssist = shoulderAssist;
			grip.Config.Start = 0f;
			grip.Config.End = 1f;
			grip.Config.Blend = 0.1f;

			Dictionary<string, (Vector3, Quaternion)> weapon =
				BuildWeapon(foreGripLocal);

			grip.DynamicProvider = (id, frame) =>
				weapon.TryGetValue(id, out (Vector3, Quaternion) trs)
					? trs
					: ((Vector3, Quaternion)?)null;

			pipeline.Add(grip);

			passContext.FrameIndex = 0;
			passContext.FrameTime = 0f;

			pipeline.ApplyFrame();

			targetPose.EvaluateWorld();

			return new Run
			{
				TargetPose = targetPose,
				Context = retarget,
				PassContext = passContext,
				Metrics = passContext.Metrics
			};
		}

		private static float MetricValue(Run run, string label, float fallback)
		{
			foreach (PassMetric metric in run.Metrics.Entries)
			{
				if (metric.PassName == "Grip Alignment"
					&& metric.Label == label)
				{
					return metric.Value;
				}
			}

			return fallback;
		}

		[Test]
		public void StockLandsOnShoulderPocket()
		{
			Run run = RunGrip(ForeGripLocal, 0f);

			Assert.IsTrue(
				run.PassContext.DynamicOverrides.ContainsKey("stock"),
				"the pass must record the adjusted stock transform");

			(Vector3 position, Quaternion rotation) =
				run.PassContext.DynamicOverrides["stock"];

			RetargetTestRigs.AssertVector(
				PocketPosition,
				position,
				"the adjusted stock lands on the shoulder pocket");

			// Pocket rotation is identity; the adjusted weapon frame must
			// match it (RotY(−90) · RotY(90)).
			RetargetTestRigs.AssertRotation(
				Quaternion.Identity,
				rotation,
				"the adjusted weapon adopts the pocket's frame");
		}

		[Test]
		public void HandsLandOnAdjustedGrips()
		{
			Run run = RunGrip(ForeGripLocal, 0f);

			SkeletonModel target = run.Context.Target;

			int handR = target.IndexOf("handR");
			int handL = target.IndexOf("handL");

			RetargetTestRigs.AssertVector(
				AdjustedGrip,
				run.TargetPose.WorldPositions[handR],
				"the right hand lands on the adjusted grip",
				LANDING_TOLERANCE);

			RetargetTestRigs.AssertVector(
				AdjustedForeGrip,
				run.TargetPose.WorldPositions[handL],
				"the left hand lands on the adjusted fore-grip",
				LANDING_TOLERANCE);

			Assert.LessOrEqual(
				MetricValue(run, "RightHand.Residual", float.MaxValue),
				LANDING_TOLERANCE,
				"the right hand residual is within IK tolerance");

			Assert.LessOrEqual(
				MetricValue(run, "LeftHand.Residual", float.MaxValue),
				LANDING_TOLERANCE,
				"the left hand residual is within IK tolerance");
		}

		[Test]
		public void MetricsReportWeaponAdjustmentMagnitude()
		{
			Run run = RunGrip(ForeGripLocal, 0f);

			// t = pocket − stock = (−0.4, 0.3, −0.25); |t| ≈ 0.559017.
			float distance = MetricValue(
				run, "Weapon.AdjustmentDistance", float.NaN);

			Assert.AreEqual(
				0.559017f,
				distance,
				1e-4f,
				"the weapon adjustment translation magnitude is reported");

			// The alignment rotation is RotY(−90): π/2.
			float angle = MetricValue(
				run, "Weapon.AdjustmentAngle", float.NaN);

			Assert.AreEqual(
				MathF.PI / 2f,
				angle,
				1e-4f,
				"the weapon adjustment rotation magnitude is reported " +
				"(radians)");
		}

		[Test]
		public void ShoulderAssist_ChangesShoulderRotation_WhenReachIsShort()
		{
			Run withoutAssist = RunGrip(FarForeGripLocal, 0f);
			Run withAssist = RunGrip(FarForeGripLocal, 1f);

			SkeletonModel target = withoutAssist.Context.Target;

			int clavL = target.IndexOf("clavL");
			int handL = target.IndexOf("handL");

			Quaternion rest = Quaternion.Identity;
			Quaternion assist0 =
				withoutAssist.TargetPose.Local[clavL].LocalRotation;
			Quaternion assist1 =
				withAssist.TargetPose.Local[clavL].LocalRotation;

			Assert.IsFalse(
				NumericsHelpers.EqualsExact(assist0, assist1),
				"ShoulderAssist=1 must nudge the shoulder (clavicle) bone's " +
				"local rotation relative to ShoulderAssist=0");

			float assist0Angle = RetargetTestRigs.AngleBetween(rest, assist0);

			Assert.LessOrEqual(
				assist0Angle,
				1e-4f,
				"ShoulderAssist=0 leaves the shoulder untouched");

			float assist1Angle = RetargetTestRigs.AngleBetween(rest, assist1);

			Assert.Greater(
				assist1Angle,
				1e-3f,
				"ShoulderAssist=1 visibly rotates the shoulder toward the " +
				"unreachable fore-grip");

			float residual0 = MetricValue(
				withoutAssist, "LeftHand.Residual", float.MaxValue);
			float residual1 = MetricValue(
				withAssist, "LeftHand.Residual", float.MaxValue);

			// Hand-computed fixture: ~0.420 without assist, ~0.342 with
			// (the assist lands the hand exactly on the shoulder→goal ray;
			// the remaining residual is radial shortfall the rotation
			// cannot fix).
			Assert.Greater(residual0, 0.1f,
				"fixture sanity: the far fore-grip is unreachable");
			Assert.LessOrEqual(
				residual1,
				residual0 - 0.05f,
				"the assist pushes a visible share of the residual " +
				"up-chain");

			Assert.IsFalse(
				NumericsHelpers.EqualsExact(
					withoutAssist.TargetPose.WorldPositions[handL],
					withAssist.TargetPose.WorldPositions[handL]),
				"the assisted left hand lands elsewhere (the shoulder " +
				"nudge moves it toward the goal)");
		}

		[Test]
		public void DisabledHandIsLeftAtFkPose()
		{
			Run run = RunGrip(ForeGripLocal, 0f, alignLeftHand: false);

			SkeletonModel target = run.Context.Target;

			int handR = target.IndexOf("handR");
			int handL = target.IndexOf("handL");

			RetargetTestRigs.AssertVector(
				AdjustedGrip,
				run.TargetPose.WorldPositions[handR],
				"the enabled right hand still lands on the grip",
				LANDING_TOLERANCE);

			Assert.IsTrue(
				NumericsHelpers.EqualsExact(
					target.RestWorldPositions[handL],
					run.TargetPose.WorldPositions[handL]),
				"the disabled left hand keeps its FK (rest) world position");
		}

		[Test]
		public void IsDeterministicAcrossRuns()
		{
			Run first = RunGrip(ForeGripLocal, 0f);
			Run second = RunGrip(ForeGripLocal, 0f);

			SkeletonModel target = first.Context.Target;

			for (int i = 0; i < target.BoneCount; i++)
			{
				Assert.IsTrue(
					NumericsHelpers.EqualsExact(
						first.TargetPose.Local[i].LocalRotation,
						second.TargetPose.Local[i].LocalRotation),
					$"determinism: local rotation of " +
					$"'{target.Bones[i].Id}'");
			}
		}
	}
}
