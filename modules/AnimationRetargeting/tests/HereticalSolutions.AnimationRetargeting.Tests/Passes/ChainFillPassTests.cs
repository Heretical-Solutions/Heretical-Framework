using System;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Passes;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.IK;
using HereticalSolutions.IK.DI;

using HereticalSolutions.Math;

using HereticalSolutions.AnimationRetargeting.Tests.Retargeting;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Passes
{
	/// <summary>
	/// <see cref="ChainFillPass"/> landing and distribution: a 1-bone neck
	/// source chain (neck, head) fills a 3-bone neck target chain
	/// (neck1, neck2, neck3, head) — the semantic head lands on its
	/// retargeted world orientation via the per-chain selected IK solver,
	/// and the intermediate joints absorb a distributed share of the
	/// source endpoint delta.
	/// </summary>
	/// <remarks>
	/// The fixture is a straight +Y chain with identity rest rotations and
	/// unit links: every bone's bone direction is +Y in its rest local
	/// frame, so the retargeted head world orientation under a 45° pitch
	/// of the source neck is exactly <c>RotX(45)</c>. The cumulative world
	/// bend across the three intermediate links eases toward the
	/// endpoint's full transfer (0°, 15°, 30°, 45° with uniform weights)
	/// before the IK landing re-aims the links to meet the exact head
	/// orientation.
	/// </remarks>
	[TestFixture]
	public class ChainFillPassTests
	{
		// Landing must be exact within IK tolerance; the solved chain
		// iterates, so a slightly looser bound than the rigid float32
		// residue tolerance is used.
		private const float LANDING_TOLERANCE = 2e-3f;

		// Intermediates must absorb a visible share (well above solver
		// noise), while the endpoint stays at its full mapped transfer.
		private const float MIN_DISTRIBUTED_RADIANS = 0.01f;

		private static SkeletonModel BuildSource()
		{
			SkeletonModel model = RetargetTestRigs.CreateRig(
				"root",
				RetargetTestRigs.Bone(
					"root", -1, Vector3.Zero, Quaternion.Identity),
				RetargetTestRigs.Bone(
					"neck", 0, new Vector3(0f, 1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"head", 1, new Vector3(0f, 1f, 0f), Quaternion.Identity));

			model.HipsBoneId = "root";

			return model;
		}

		private static SkeletonModel BuildTarget()
		{
			SkeletonModel model = RetargetTestRigs.CreateRig(
				"root",
				RetargetTestRigs.Bone(
					"root", -1, Vector3.Zero, Quaternion.Identity),
				RetargetTestRigs.Bone(
					"neck1", 0, new Vector3(0f, 1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"neck2", 1, new Vector3(0f, 1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"neck3", 2, new Vector3(0f, 1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"head", 3, new Vector3(0f, 1f, 0f), Quaternion.Identity));

			model.HipsBoneId = "root";

			return model;
		}

		private static BoneMappingProfile BuildProfile(EChainSolver solver)
		{
			BoneMappingProfile profile = RetargetTestRigs.CreateProfile(
				RetargetTestRigs.Map("root", "root"),
				RetargetTestRigs.Map("neck", "neck1"),
				RetargetTestRigs.Map("head", "head"));

			profile.ChainMappings = new[]
			{
				new ChainMapping
				{
					SourceChainBoneIds = new[] { "neck", "head" },
					TargetChainBoneIds =
						new[] { "neck1", "neck2", "neck3", "head" },
					IntermediateWeights = null,
					Solver = solver
				}
			};

			return profile;
		}

		private struct Run
		{
			public PoseState TargetPose;

			public RetargetContext Context;

			public PassMetrics Metrics;
		}

		private static Run RunFill(EChainSolver solver)
		{
			SkeletonModel source = BuildSource();
			SkeletonModel target = BuildTarget();

			BoneMappingProfile profile = BuildProfile(solver);

			PoseState sourcePose = RetargetTestRigs.RestPose(source);

			RetargetTestRigs.SetLocalRotation(
				sourcePose, source, "neck", RetargetTestRigs.RotX(45f));

			PoseState targetPose = RetargetTestRigs.RestPose(target);

			RetargetContext retarget = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, profile);

			var pipeline = new PassPipeline(
				new PassContext(retarget, new DefaultIKSolverFactory()));

			pipeline.Add(new FkTransferPass());
			pipeline.Add(new ChainFillPass());

			pipeline.ApplyFrame();

			return new Run
			{
				TargetPose = targetPose,
				Context = retarget,
				Metrics = pipeline.Context.Metrics
			};
		}

		[Test]
		public void Auto_LandsHeadOnRetargetedOrientation()
		{
			Run run = RunFill(EChainSolver.Auto);

			AssertHeadLanded(run);
		}

		[Test]
		public void Fabrik_LandsHeadOnRetargetedOrientation()
		{
			Run run = RunFill(EChainSolver.Fabrik);

			AssertHeadLanded(run);
		}

		[Test]
		public void Dls_LandsHeadOnRetargetedOrientation()
		{
			Run run = RunFill(EChainSolver.Dls);

			AssertHeadLanded(run);
		}

		[Test]
		public void Auto_DistributesEndpointDeltaAcrossIntermediates()
		{
			Run run = RunFill(EChainSolver.Auto);

			AssertDistribution(run);
		}

		[Test]
		public void Fabrik_DistributesEndpointDeltaAcrossIntermediates()
		{
			Run run = RunFill(EChainSolver.Fabrik);

			AssertDistribution(run);
		}

		[Test]
		public void Auto_SolverSelectionMetricRecordsLanding()
		{
			Run run = RunFill(EChainSolver.Auto);

			bool foundIterations = false;

			foreach (PassMetric metric in run.Metrics.Entries)
			{
				if (metric.PassName == "Chain Fill"
					&& metric.Label == "head.Iterations")
				{
					foundIterations = true;
				}
			}

			Assert.IsTrue(foundIterations,
				"Chain Fill must append its IK landing metrics.");
		}

		[Test]
		public void Auto_IsDeterministicAcrossRuns()
		{
			Run first = RunFill(EChainSolver.Auto);
			Run second = RunFill(EChainSolver.Auto);

			for (int i = 0; i < first.Context.Target.BoneCount; i++)
			{
				BonePose a = first.TargetPose.Local[i];
				BonePose b = second.TargetPose.Local[i];

				Assert.IsTrue(
					NumericsHelpers.EqualsExact(
						a.LocalRotation, b.LocalRotation),
					$"Determinism: local rotation of " +
					$"'{first.Context.Target.Bones[i].Id}'");
			}
		}

		// The semantic head bone's world orientation after the fill must
		// match the FK pass's own transfer for the pair (the aligned
		// world-delta result for an uncalibrated identity-rested fixture
		// is RotX(45) exactly).
		private static void AssertHeadLanded(Run run)
		{
			PoseState pose = run.TargetPose;

			pose.EvaluateWorld();

			int head = run.Context.Target.IndexOf("head");

			Quaternion expected = RetargetTestRigs.RotX(45f);

			Quaternion actual = pose.WorldRotations[head];

			float error = RetargetTestRigs.AngleBetween(expected, actual);

			Assert.LessOrEqual(
				error,
				LANDING_TOLERANCE,
				$"Head world orientation must land on the retargeted " +
				$"orientation — error {NumericsHelpers.RadToDeg(error)}°.");
		}

		private static string FmtQ(Quaternion q) => $"({q.X:F3},{q.Y:F3},{q.Z:F3},{q.W:F3})";
		private static string FmtV(Vector3 v) => $"({v.X:F3},{v.Y:F3},{v.Z:F3})";

		// The intermediate joints must absorb a distributed share of the
		// endpoint delta: every link's local rotation is non-identity, the
		// cumulative world bend across the three links increases
		// monotonically, and the endpoint carries the full mapped
		// transfer.
		private static void AssertDistribution(Run run)
		{
			SkeletonModel target = run.Context.Target;

			PoseState pose = run.TargetPose;

			pose.EvaluateWorld();

			float endpoint = NumericsHelpers.DegToRad(45f);

			float previousBend = 0f;

			for (int k = 0; k < 3; k++)
			{
				string boneId = "neck" + (k + 1);

				int index = target.IndexOf(boneId);

				float localAngle = RetargetTestRigs.AngleFromIdentity(
					pose.Local[index].LocalRotation);

				Assert.Greater(
					localAngle,
					MIN_DISTRIBUTED_RADIANS,
					$"'{boneId}' must absorb a non-identity share " +
					$"(local rotation angle).");

				float bend = RetargetTestRigs.AngleBetween(
					Quaternion.Identity,
					pose.WorldRotations[index]);

				if (k > 0)
				{
					Assert.GreaterOrEqual(
						bend,
						previousBend - LANDING_TOLERANCE,
						$"Cumulative world bend must increase " +
						$"monotonically along the chain ('{boneId}').");
				}

				previousBend = bend;
			}

			Assert.LessOrEqual(
				MathF.Abs(previousBend - endpoint),
				LANDING_TOLERANCE,
				"The chain endpoint carries the full mapped transfer " +
				"(cumulative bend of the three intermediates reaches 45°).");
		}
	}
}
