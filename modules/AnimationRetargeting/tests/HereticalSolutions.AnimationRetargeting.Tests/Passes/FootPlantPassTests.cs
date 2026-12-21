using System;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Mapping;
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
	/// <see cref="FootPlantPass"/> — a scripted walk-ish source track (the
	/// source foot lifts, swings, plants, and lifts off) drives contact
	/// detection; during the plant interval the target foot is pinned at
	/// the contact-start position (horizontally scaled by the target/source
	/// leg-length ratio when ScaleStride) via IK, and outside the
	/// interval the FK result is untouched. The skate metric stays at zero
	/// (the pin is static and the solve deterministic).
	/// </summary>
	/// <remarks>
	/// Fixture (all hand-computed). Source: root (origin) → upperLeg
	/// (0,0.64,0) → lowerLeg (0,0.32,0.24) → foot (0,0,0) — links
	/// |(0,−0.32,0.24)| = |(0,−0.32,−0.24)| = 0.4, leg length 0.8. Target:
	/// the same shape scaled 1.25× (links 0.5 + 0.5, leg length 1.0, foot
	/// rest at (0,0,0)) — the leg ratio is 1.25. The track scripts the
	/// source foot's local position (its parents stay at rest, so local =
	/// world delta directly): frames 0..9 swing (lifted ≥ 0.1, moving),
	/// frames 10..20 planted at (0.15, 0, 0.1), frames 21..30 swing away.
	/// With the height threshold 0.05 and the velocity threshold 0.5 m/s
	/// (backward difference), the contact interval is frames 11..20 (frame
	/// 10's backward difference still shows the swing), i.e. t ∈
	/// [0.3667, 0.6667]; with PlantBlend 0.1 s the full pin holds on frames
	/// 14..17. The pin is the contact-start position (0.15, 0, 0.1);
	/// scaled about the source root (origin) by 1.25: (0.1875, 0, 0.125).
	/// Both are reachable by the target leg (max reach 1.0 from the hip at
	/// (0,0.8,0)).
	/// </remarks>
	[TestFixture]
	public class FootPlantPassTests
	{
		// IK landing: the two-bone solver converges to its 1 mm tolerance.
		private const float LANDING_TOLERANCE = 2e-3f;

		private const float FRAME_RATE = 30f;

		private const float DURATION = 1f;

		private const int FRAME_COUNT = 31;

		// Contact frames 11..20; full-pin frames 14..17 (see remarks).
		private const int FIRST_UNTOUCHED_AFTER = 21;

		private static readonly Vector3 ContactPosition =
			new Vector3(0.15f, 0f, 0.1f);

		private static readonly Vector3 PinUnscaled =
			new Vector3(0.15f, 0f, 0.1f);

		private static readonly Vector3 PinScaled =
			new Vector3(0.1875f, 0f, 0.125f);

		private const float LEG_RATIO = 1.25f;

		private static SkeletonModel BuildSource()
		{
			SkeletonModel model = RetargetTestRigs.CreateRig(
				"sRoot",
				RetargetTestRigs.Bone(
					"sRoot", -1, Vector3.Zero, Quaternion.Identity),
				RetargetTestRigs.Bone(
					"sUpperLeg", 0,
					new Vector3(0f, 0.64f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"sLowerLeg", 1,
					new Vector3(0f, -0.32f, 0.24f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"sFoot", 2,
					new Vector3(0f, -0.32f, -0.24f), Quaternion.Identity));

			model.HipsBoneId = "sRoot";

			return model;
		}

		private static SkeletonModel BuildTarget()
		{
			SkeletonModel model = RetargetTestRigs.CreateRig(
				"tRoot",
				RetargetTestRigs.Bone(
					"tRoot", -1, Vector3.Zero, Quaternion.Identity),
				RetargetTestRigs.Bone(
					"tUpperLeg", 0,
					new Vector3(0f, 0.8f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"tLowerLeg", 1,
					new Vector3(0f, -0.4f, 0.3f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"tFoot", 2,
					new Vector3(0f, -0.4f, -0.3f), Quaternion.Identity));

			model.HipsBoneId = "tRoot";

			return model;
		}

		// The source foot's world position per frame (see remarks).
		private static Vector3 FootWorld(int frame)
		{
			if (frame < 10)
			{
				return new Vector3(
					0.015f * frame,
					0.1f + 0.1f * MathF.Sin(
						MathF.PI * (frame + 0.5f) / 10f),
					0.01f * frame);
			}

			if (frame <= 20)
			{
				return ContactPosition;
			}

			return new Vector3(
				0.15f + 0.01f * (frame - 20),
				0.1f + 0.1f * MathF.Sin(
					MathF.PI * (frame - 20.5f) / 10f),
				0.1f);
		}

		private static SampledTrack BuildTrack(SkeletonModel source)
		{
			BonePose[] rest = RetargetTestRigs.RestPose(source).Local;

			int foot = source.IndexOf("sFoot");

			// The foot's parent (lowerLeg) is static at rest world
			// (0, 0.32, 0.24) with identity rotation, so the scripted local
			// position is the world position minus that offset.
			Vector3 parentWorld = new Vector3(0f, 0.32f, 0.24f);

			var frames = new BonePose[FRAME_COUNT][];

			for (int f = 0; f < FRAME_COUNT; f++)
			{
				var row = new BonePose[source.BoneCount];

				Array.Copy(rest, row, source.BoneCount);

				row[foot].LocalPosition = FootWorld(f) - parentWorld;

				frames[f] = row;
			}

			return new SampledTrack
			{
				FrameRate = FRAME_RATE,
				Duration = DURATION,
				Frames = frames
			};
		}

		private struct Run
		{
			public Vector3[] FootWorlds;

			public Quaternion[] FootLocals;

			public PassMetrics Metrics;

			public SkeletonModel Target;
		}

		private static Run RunPlant(bool scaleStride, bool withPass = true)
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

			if (withPass)
			{
				var plant = new FootPlantPass();

				plant.Config.Feet = new[]
				{
					new FootPlantConfig
					{
						FootId = "L",
						SourceFootBoneId = "sFoot",
						ChainBoneIds =
							new[] { "tUpperLeg", "tLowerLeg", "tFoot" },
						Solver = EChainSolver.Auto
					}
				};

				plant.Config.GroundHeight = 0f;
				plant.Config.ContactHeightThreshold = 0.05f;
				plant.Config.ContactVelocityThreshold = 0.5f;
				plant.Config.PlantBlend = 0.1f;
				plant.Config.ScaleStride = scaleStride;

				pipeline.Add(plant);
			}

			SampledTrack track = BuildTrack(source);

			BonePose[][] frames = track.Frames;

			// The foot plant pass consumes the track for contact detection
			// (PassPipeline.ApplyTrack publishes it the same way).
			passContext.Track = track;

			int footIndex = target.IndexOf("tFoot");

			var run = new Run
			{
				FootWorlds = new Vector3[frames.Length],
				FootLocals = new Quaternion[frames.Length],
				Metrics = passContext.Metrics,
				Target = target
			};

			for (int f = 0; f < frames.Length; f++)
			{
				for (int bone = 0; bone < source.BoneCount; bone++)
				{
					retarget.SourcePose.SetLocal(bone, frames[f][bone]);
				}

				passContext.FrameIndex = f;

				passContext.FrameTime = MathF.Min(
					f / track.FrameRate,
					track.Duration);

				pipeline.ApplyFrame();

				targetPose.EvaluateWorld();

				run.FootWorlds[f] = targetPose.WorldPositions[footIndex];

				run.FootLocals[f] =
					targetPose.Local[footIndex].LocalRotation;
			}

			return run;
		}

		[Test]
		public void FootIsPinnedDuringPlantInterval()
		{
			Run run = RunPlant(scaleStride: true);

			// Full-pin frames 14..17 (blend ramps settle by t=0.4667).
			for (int f = 14; f <= 17; f++)
			{
				float distance = Vector3.Distance(
					run.FootWorlds[f],
					PinScaled);

				Assert.LessOrEqual(
					distance,
					LANDING_TOLERANCE,
					$"frame {f}: the target foot must be pinned at the " +
					$"(stride-scaled) contact position (distance " +
					$"{distance}).");
			}

			// Sanity: the pin actually engaged (the rest foot sits at the
			// origin, ~0.23 from the pin).
			Assert.Greater(
				Vector3.Distance(run.FootWorlds[15], Vector3.Zero),
				0.1f,
				"the pin must move the foot off its rest position " +
				"(the test is vacuous otherwise)");
		}

		[Test]
		public void SkateMetricIsZeroDuringPlant()
		{
			Run run = RunPlant(scaleStride: true);

			float lastSkate = float.NaN;

			bool sawSkate = false;

			foreach (PassMetric metric in run.Metrics.Entries)
			{
				if (metric.PassName == "Foot Plant"
					&& metric.Label == "foot.L.Skate")
				{
					sawSkate = true;

					lastSkate = metric.Value;
				}
			}

			Assert.IsTrue(sawSkate,
				"the pass must append the skate metric during plant " +
				"intervals");

			// The FK pass resets the chain to rest every frame, so every
			// full-pin frame solves identically: zero drift exactly.
			Assert.LessOrEqual(
				lastSkate,
				1e-6f,
				$"the foot must not slide while planted (skate " +
				$"{lastSkate})");
		}

		[Test]
		public void FkUntouchedOutsidePlantInterval()
		{
			Run run = RunPlant(scaleStride: true);

			int footIndex = run.Target.IndexOf("tFoot");

			// The skeleton's own rest cache shares PoseState's float
			// arithmetic, so the comparison is bit-exact.
			Vector3 restWorld = run.Target.RestWorldPositions[footIndex];

			for (int f = 0; f < run.FootWorlds.Length; f++)
			{
				// Frames 12..19 are the blend zones (the foot is mid-blend,
				// not FK); frames 11 and 20 carry envelope exactly 0 and
				// frames ≤ 10 / ≥ 21 hold no interval — all untouched.
				if (f >= 12 && f <= 19)
				{
					continue;
				}

				Assert.IsTrue(
					NumericsHelpers.EqualsExact(
						restWorld,
						run.FootWorlds[f]),
					$"frame {f}: outside the plant blend the FK result " +
					$"must be untouched (expected exact rest {restWorld}, " +
					$"actual {run.FootWorlds[f]}).");
			}
		}

		[Test]
		public void StrideScalingMovesPinByLegRatio()
		{
			Run scaled = RunPlant(scaleStride: true);
			Run unscaled = RunPlant(scaleStride: false);

			for (int f = 14; f <= 17; f++)
			{
				RetargetTestRigs.AssertVector(
					PinScaled,
					scaled.FootWorlds[f],
					$"scaled pin, frame {f}",
					LANDING_TOLERANCE);

				RetargetTestRigs.AssertVector(
					PinUnscaled,
					unscaled.FootWorlds[f],
					$"unscaled pin, frame {f}",
					LANDING_TOLERANCE);

				// Proportionality: the scaled pin's XZ is the unscaled
				// pin's XZ times the leg ratio (the pivot is the source
				// root at the origin).
				Vector2 scaledXZ = new Vector2(
					scaled.FootWorlds[f].X,
					scaled.FootWorlds[f].Z);

				Vector2 unscaledXZ = new Vector2(
					unscaled.FootWorlds[f].X,
					unscaled.FootWorlds[f].Z);

				Assert.LessOrEqual(
					Vector2.Distance(scaledXZ, unscaledXZ * LEG_RATIO),
					3e-3f,
					$"frame {f}: the stride scaling must move the pin " +
					$"proportionally to the leg ratio ({LEG_RATIO}).");
			}
		}

		[Test]
		public void MetricsReportEnvelopeAndSolve()
		{
			Run run = RunPlant(scaleStride: true);

			bool sawFullEnvelope = false;
			bool sawSolved = false;

			foreach (PassMetric metric in run.Metrics.Entries)
			{
				if (metric.PassName != "Foot Plant")
				{
					continue;
				}

				if (metric.Label == "foot.L.Envelope"
					&& metric.Value == 1f)
				{
					sawFullEnvelope = true;
				}

				if (metric.Label == "foot.L.Solved" && metric.Value == 1f)
				{
					sawSolved = true;
				}
			}

			Assert.IsTrue(sawFullEnvelope,
				"the pass must report the full pin envelope inside the " +
				"plant interval");
			Assert.IsTrue(sawSolved,
				"the pass must report its solves");
		}

		[Test]
		public void WithoutTrack_IsNoOp()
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

			var plant = new FootPlantPass();

			plant.Config.Feet = new[]
			{
				new FootPlantConfig
				{
					FootId = "L",
					SourceFootBoneId = "sFoot",
					ChainBoneIds =
						new[] { "tUpperLeg", "tLowerLeg", "tFoot" }
				}
			};

			pipeline.Add(plant);

			// No track: single-frame application at an arbitrary time.
			passContext.FrameIndex = 0;
			passContext.FrameTime = 0.5f;

			pipeline.ApplyFrame();

			targetPose.EvaluateWorld();

			int footIndex = target.IndexOf("tFoot");

			Assert.IsTrue(
				NumericsHelpers.EqualsExact(
					target.RestWorldPositions[footIndex],
					targetPose.WorldPositions[footIndex]),
				"without a track the pass is a no-op (contact detection " +
				"consumes the source track)");
		}

		[Test]
		public void IsDeterministicAcrossRuns()
		{
			Run first = RunPlant(scaleStride: true);
			Run second = RunPlant(scaleStride: true);

			for (int f = 0; f < first.FootLocals.Length; f++)
			{
				Assert.IsTrue(
					NumericsHelpers.EqualsExact(
						first.FootLocals[f],
						second.FootLocals[f]),
					$"determinism: foot local rotation, frame {f}");

				Assert.IsTrue(
					NumericsHelpers.EqualsExact(
						first.FootWorlds[f],
						second.FootWorlds[f]),
					$"determinism: foot world position, frame {f}");
			}
		}
	}
}
