using System.Numerics;

using HereticalSolutions.Animation.Clips;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Baking;
using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Passes;
using HereticalSolutions.AnimationRetargeting.Skeleton;
using HereticalSolutions.AnimationRetargeting.Tests.Retargeting;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Baking
{
	/// <summary>
	/// <see cref="RetargetValidationReport"/> on synthetic baked pairs
	/// with hand-computed coverage and fidelity numbers, plus the foot
	/// skate aggregation over hand-built <see cref="PassMetrics"/>.
	/// </summary>
	/// <remarks>
	/// Fixture rigs: source root→spine, target pelvis→chest, all rest
	/// rotations identity. A 2-frame track yaws the source root by 90° at
	/// frame 1, so EVERY source bone's world delta at frame 1 is
	/// RotY(90°). The hand-built "known error" baked clip yaws the target
	/// root by 80° instead, making every mapped pair deviate by exactly
	/// 10° at frame 1 (0° at frame 0).
	/// </remarks>
	[TestFixture]
	public class RetargetValidationReportTests
	{
		private const float TOLERANCE = 1e-4f;

		// 10° in radians (the hand-computed known transfer error).
		private static readonly float TEN_DEGREES =
			10f * (System.MathF.PI / 180f);

		#region Fixtures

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

		private static BoneMappingProfile BuildFullProfile()
		{
			return RetargetTestRigs.CreateProfile(
				RetargetTestRigs.Map("root", "pelvis"),
				RetargetTestRigs.Map("spine", "chest"));
		}

		// The baked clip, hand-built with the target root yawed by
		// bakedYawDegrees at frame 1 (chest keeps identity local, so its
		// world delta equals the pelvis').
		private static AnimationClipData BuildBakedClip(
			SkeletonModel target,
			float bakedYawDegrees)
		{
			BonePose[] rest = RetargetTestRigs.RestPose(target).Local;

			var frame0 = new BonePose[target.BoneCount];
			var frame1 = new BonePose[target.BoneCount];

			System.Array.Copy(rest, frame0, target.BoneCount);
			System.Array.Copy(rest, frame1, target.BoneCount);

			frame1[0].LocalRotation = RetargetTestRigs.RotY(bakedYawDegrees);

			var track = new SampledTrack
			{
				FrameRate = 30f,
				Duration = 1f / 30f,
				Frames = new[] { frame0, frame1 },
			};

			return SampledTrackConverter.ToClipData(track, target, "baked");
		}

		private static SampledTrack RecordSourceTrack(
			SkeletonModel source,
			float yawDegrees)
		{
			return SampledTrack.Record(
				new ScriptedRootYawSampler("root", yawDegrees),
				source,
				30f);
		}

		#endregion

		[Test]
		public void Build_FullMappingPerfectBake_ReportsFullCoverageAndZeroDeviation()
		{
			SkeletonModel source = BuildSource();
			SkeletonModel target = BuildTarget();

			BoneMappingProfile profile = BuildFullProfile();

			SampledTrack track = RecordSourceTrack(source, 90f);

			// The exact bake (80 → 90 mismatch absent): hand-built clip
			// with the target yawed by the full 90°.
			AnimationClipData clip = BuildBakedClip(target, 90f);

			RetargetValidationReport report = RetargetValidationReport.Build(
				source, target, profile, track, clip, null);

			Assert.AreEqual("baked", report.ClipName);
			Assert.AreEqual(100f, report.CoveragePercent, TOLERANCE);
			Assert.AreEqual(0, report.UnmappedDeformingBones.Length);
			Assert.AreEqual(2, report.MappedPairCount);
			Assert.AreEqual(2, report.FrameCount);

			Assert.AreEqual(0f, report.PerFrameRmsAngularDeviation[0],
				TOLERANCE);
			Assert.AreEqual(0f, report.PerFrameRmsAngularDeviation[1],
				TOLERANCE);
			Assert.AreEqual(0f, report.PerFrameMaxAngularDeviation[1],
				TOLERANCE);
			Assert.AreEqual(0f, report.AggregateRmsAngularDeviation,
				TOLERANCE);
			Assert.AreEqual(0f, report.AggregateMaxAngularDeviation,
				TOLERANCE);

			// No pass metrics handed in: empty dump, zero skate.
			Assert.AreEqual(0, report.PassMetrics.Length);
			Assert.AreEqual(0f, report.MeanFootSkate);
			Assert.AreEqual(0f, report.MaxFootSkate);
		}

		[Test]
		public void Build_PartialMapping_ReportsCoverageAndUnmappedDeformingBones()
		{
			SkeletonModel source = BuildSource();
			SkeletonModel target = BuildTarget();

			// Only root→pelvis mapped; spine is a retarget-enabled
			// deforming bone without a target.
			BoneMappingProfile profile = RetargetTestRigs.CreateProfile(
				RetargetTestRigs.Map("root", "pelvis"));

			SampledTrack track = RecordSourceTrack(source, 90f);

			AnimationClipData clip = BuildBakedClip(target, 90f);

			RetargetValidationReport report = RetargetValidationReport.Build(
				source, target, profile, track, clip, null);

			Assert.AreEqual(50f, report.CoveragePercent, TOLERANCE);
			Assert.AreEqual(new[] { "spine" }, report.UnmappedDeformingBones);

			// Only the mapped pair feeds the fidelity metric.
			Assert.AreEqual(1, report.MappedPairCount);
			Assert.AreEqual(0f, report.AggregateMaxAngularDeviation,
				TOLERANCE);
		}

		[Test]
		public void Build_KnownTransferError_ReportsHandComputedDeviation()
		{
			SkeletonModel source = BuildSource();
			SkeletonModel target = BuildTarget();

			BoneMappingProfile profile = BuildFullProfile();

			SampledTrack track = RecordSourceTrack(source, 90f);

			// The baked clip lands 10° short on the root (and, via the
			// parent frame, on the chest too).
			AnimationClipData clip = BuildBakedClip(target, 80f);

			RetargetValidationReport report = RetargetValidationReport.Build(
				source, target, profile, track, clip, null);

			Assert.AreEqual(2, report.MappedPairCount);
			Assert.AreEqual(2, report.FrameCount);

			// Frame 0: rest pose, no deviation. Frame 1: both pairs deviate
			// by exactly 10°, so RMS and max coincide.
			Assert.AreEqual(0f, report.PerFrameRmsAngularDeviation[0],
				TOLERANCE);
			Assert.AreEqual(TEN_DEGREES,
				report.PerFrameRmsAngularDeviation[1], TOLERANCE);
			Assert.AreEqual(TEN_DEGREES,
				report.PerFrameMaxAngularDeviation[1], TOLERANCE);

			// Aggregate over 4 samples: (0, 0, d, d) → RMS = d/√2, max = d.
			float expectedRms =
				TEN_DEGREES / System.MathF.Sqrt(2f);

			Assert.AreEqual(expectedRms, report.AggregateRmsAngularDeviation,
				TOLERANCE);
			Assert.AreEqual(TEN_DEGREES, report.AggregateMaxAngularDeviation,
				TOLERANCE);
		}

		[Test]
		public void Build_FootSkateMetrics_AggregatesPerFootFinalValues()
		{
			SkeletonModel source = BuildSource();
			SkeletonModel target = BuildTarget();

			BoneMappingProfile profile = BuildFullProfile();

			SampledTrack track = RecordSourceTrack(source, 90f);

			AnimationClipData clip = BuildBakedClip(target, 90f);

			var metrics = new PassMetrics();

			// Two frames worth of running means for the left foot (the
			// LAST one is the final value), one for the right foot, and a
			// non-skate metric that must be ignored by the aggregation.
			metrics.Append("Foot Plant", "foot.LeftFoot.Skate", 0.01f);
			metrics.Append("Foot Plant", "foot.LeftFoot.Envelope", 1f);
			metrics.Append("Foot Plant", "foot.LeftFoot.Skate", 0.02f);
			metrics.Append("Foot Plant", "foot.RightFoot.Skate", 0.05f);

			RetargetValidationReport report = RetargetValidationReport.Build(
				source, target, profile, track, clip, metrics);

			// Mean of the per-foot finals: (0.02 + 0.05) / 2.
			Assert.AreEqual(0.035f, report.MeanFootSkate, TOLERANCE);
			Assert.AreEqual(0.05f, report.MaxFootSkate, TOLERANCE);

			// The raw dump preserves every entry in append order.
			Assert.AreEqual(4, report.PassMetrics.Length);
			Assert.AreEqual("Foot Plant", report.PassMetrics[0].PassName);
			Assert.AreEqual("foot.LeftFoot.Skate",
				report.PassMetrics[0].Label);
			Assert.AreEqual(0.01f, report.PassMetrics[0].Value, TOLERANCE);
			Assert.AreEqual("foot.LeftFoot.Envelope",
				report.PassMetrics[1].Label);
			Assert.AreEqual("foot.RightFoot.Skate",
				report.PassMetrics[3].Label);
		}
	}
}
