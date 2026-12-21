using System;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Animation;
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
	/// <see cref="LocatorCorrectionPass"/> — the grenade-from-belt
	/// scenario, headless: the source hand orbits (tracking locator), the
	/// belt pouch is a static locator on the target rig's world, and during
	/// the correction window the target hand lands on the belt via IK.
	/// Outside the blended window the FK result is untouched; inside the
	/// blend zones the correction is envelope-scaled (no pops).
	/// </summary>
	/// <remarks>
	/// Fixture (all hand-computed): source root (origin) → hand (1,0,0),
	/// the hand's local position scripted on a 0.5-radius orbit. Target:
	/// root → upperArm (0,1,0) → lowerArm (+0.3 X) → hand (+0.3 X) — a
	/// 2-joint arm, reach 0.6, hand at rest at (0.6, 1, 0). Belt locator
	/// static at (0.3, 0.9, 0.2): 0.374 from the shoulder (reachable), off
	/// the FK path. Window [0.3, 0.7] s, blend 0.15 s at 30 fps: full
	/// effect on frames 9..21, blend zones frames 5..8 and 22..25,
	/// untouched frames ≤ 4 and ≥ 26.
	/// </remarks>
	[TestFixture]
	public class LocatorCorrectionPassTests
	{
		// IK landing: the two-bone solver converges to its 1 mm tolerance.
		private const float LANDING_TOLERANCE = 2e-3f;

		private const float FRAME_RATE = 30f;

		private const float DURATION = 1f;

		private const float WINDOW_START = 0.3f;

		private const float WINDOW_END = 0.7f;

		private const float BLEND = 0.15f;

		private static readonly Vector3 BeltPosition =
			new Vector3(0.3f, 0.9f, 0.2f);

		private static readonly Vector3 HandRestPosition =
			new Vector3(0.6f, 1f, 0f);

		private static SkeletonModel BuildSource()
		{
			SkeletonModel model = RetargetTestRigs.CreateRig(
				"root",
				RetargetTestRigs.Bone(
					"root", -1, Vector3.Zero, Quaternion.Identity),
				RetargetTestRigs.Bone(
					"hand", 0, new Vector3(1f, 0f, 0f), Quaternion.Identity));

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
					"upperArm", 0, new Vector3(0f, 1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"lowerArm", 1, new Vector3(0.3f, 0f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"hand", 2, new Vector3(0.3f, 0f, 0f), Quaternion.Identity));

			model.HipsBoneId = "root";

			return model;
		}

		// The source hand orbits the source root on a 0.5 radius in XZ
		// (local position scripted; the root is identity, so local ==
		// world).
		private static SampledTrack BuildTrack(SkeletonModel source)
		{
			BonePose[] rest = RetargetTestRigs.RestPose(source).Local;

			int hand = source.IndexOf("hand");

			int frameCount = 31;

			var frames = new BonePose[frameCount][];

			for (int f = 0; f < frameCount; f++)
			{
				var row = new BonePose[source.BoneCount];

				Array.Copy(rest, row, source.BoneCount);

				float angle = MathF.PI * 2f * f / FRAME_RATE;

				row[hand].LocalPosition = new Vector3(
					MathF.Cos(angle) * 0.5f,
					0f,
					MathF.Sin(angle) * 0.5f);

				frames[f] = row;
			}

			return new SampledTrack
			{
				FrameRate = FRAME_RATE,
				Duration = DURATION,
				Frames = frames
			};
		}

		private static LocatorSet BuildLocators()
		{
			return new LocatorSet
			{
				Name = "grenade",
				Definitions = new[]
				{
					// Tracking source: the grenade in the source hand.
					new LocatorDefinition
					{
						Id = "srcHand",
						BoneId = "hand",
						LocalOffset = Vector3.Zero,
						LocalRotationOffset = Quaternion.Identity
					},
					// Correction target: the belt pouch, static in the
					// target rig's world.
					new LocatorDefinition
					{
						Id = "belt",
						BoneId = null,
						LocalOffset = BeltPosition,
						LocalRotationOffset = Quaternion.Identity
					}
				}
			};
		}

		private struct Run
		{
			public Vector3[] HandWorlds;

			public Quaternion[] HandLocals;

			public PassMetrics Metrics;

			public SkeletonModel Target;
		}

		private static Run RunCorrection(bool withCorrectionPass)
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

			if (withCorrectionPass)
			{
				var correction = new LocatorCorrectionPass();

				correction.Config.Locators = BuildLocators();
				correction.Config.SourceTrackingLocatorId = "srcHand";
				correction.Config.TargetLocatorId = "belt";
				correction.Config.EffectorBoneId = "hand";
				correction.Config.ChainBoneIds =
					new[] { "upperArm", "lowerArm", "hand" };
				correction.Config.Start = WINDOW_START;
				correction.Config.End = WINDOW_END;
				correction.Config.Blend = BLEND;

				pipeline.Add(correction);
			}

			SampledTrack track = BuildTrack(source);

			BonePose[][] frames = track.Frames;

			int handIndex = target.IndexOf("hand");

			var run = new Run
			{
				HandWorlds = new Vector3[frames.Length],
				HandLocals = new Quaternion[frames.Length],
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

				run.HandWorlds[f] = targetPose.WorldPositions[handIndex];

				run.HandLocals[f] = targetPose.Local[handIndex].LocalRotation;
			}

			return run;
		}

		// Mirrors the pass's window envelope (smoothstep ramps of BLEND
		// seconds around [WINDOW_START, WINDOW_END]).
		private static float ExpectedEnvelope(float time)
		{
			if (time < WINDOW_START - BLEND || time > WINDOW_END + BLEND)
			{
				return 0f;
			}

			if (time < WINDOW_START)
			{
				float x = (time - (WINDOW_START - BLEND)) / BLEND;

				return x * x * (3f - 2f * x);
			}

			if (time > WINDOW_END)
			{
				float x = 1f - (time - WINDOW_END) / BLEND;

				return x * x * (3f - 2f * x);
			}

			return 1f;
		}

		private static float FrameTime(int frame)
		{
			return MathF.Min(frame / FRAME_RATE, DURATION);
		}

		[Test]
		public void HandLandsOnBeltWithinWindow()
		{
			Run run = RunCorrection(true);

			for (int f = 9; f <= 21; f++)
			{
				float distance = Vector3.Distance(
					run.HandWorlds[f],
					BeltPosition);

				Assert.LessOrEqual(
					distance,
					LANDING_TOLERANCE,
					$"frame {f} (t={FrameTime(f):F3}): the hand must land " +
					$"on the belt within the correction window " +
					$"(distance {distance}).");
			}
		}

		[Test]
		public void FkMotionUntouchedOutsideWindow()
		{
			Run run = RunCorrection(true);

			// The skeleton's own rest cache shares PoseState's float
			// arithmetic, so the comparison is bit-exact.
			Vector3 restWorld = run.Target.RestWorldPositions[
				run.Target.IndexOf("hand")];

			for (int f = 0; f < run.HandWorlds.Length; f++)
			{
				float time = FrameTime(f);

				if (time >= WINDOW_START - BLEND
					&& time <= WINDOW_END + BLEND)
				{
					continue;
				}

				Assert.IsTrue(
					NumericsHelpers.EqualsExact(
						restWorld,
						run.HandWorlds[f]),
					$"frame {f} (t={time:F3}): outside the blended window " +
					$"the FK result must be untouched (expected exact " +
					$"rest {restWorld}, actual {run.HandWorlds[f]}).");
			}
		}

		[Test]
		public void BlendEnvelopeScalesCorrection_NoPopAtWindowEdges()
		{
			Run run = RunCorrection(true);

			float gap = Vector3.Distance(BeltPosition, HandRestPosition);

			for (int f = 0; f < run.HandWorlds.Length; f++)
			{
				float envelope = ExpectedEnvelope(FrameTime(f));

				float deviation = Vector3.Distance(
					run.HandWorlds[f],
					HandRestPosition);

				Assert.LessOrEqual(
					deviation,
					envelope * gap + LANDING_TOLERANCE,
					$"frame {f} (t={FrameTime(f):F3}): the correction must " +
					$"be envelope-scaled (deviation {deviation}, envelope " +
					$"{envelope}).");
			}

			// No pop: consecutive frames move the hand continuously. The
			// envelope's steepest slope is 1.5/BLEND per second
			// (smoothstep), i.e. ~1/3 per frame at 30 fps over a 0.15 s
			// blend; the full belt gap is ~0.374.
			for (int f = 1; f < run.HandWorlds.Length; f++)
			{
				float step = Vector3.Distance(
					run.HandWorlds[f],
					run.HandWorlds[f - 1]);

				Assert.LessOrEqual(
					step,
					0.15f,
					$"frame {f}: the hand must move continuously (no pop " +
					$"at the window edges; step {step}).");
			}

			// Sanity: the correction actually engaged.
			float maxDeviation = 0f;

			for (int f = 0; f < run.HandWorlds.Length; f++)
			{
				maxDeviation = MathF.Max(
					maxDeviation,
					Vector3.Distance(run.HandWorlds[f], HandRestPosition));
			}

			Assert.Greater(
				maxDeviation,
				gap * 0.9f,
				"the hand must actually travel to the belt (the test is " +
				"vacuous otherwise)");
		}

		[Test]
		public void MetricsReportGoalDistanceEnvelopeAndSourceGap()
		{
			Run run = RunCorrection(true);

			bool sawSolved = false;
			bool sawFullEnvelope = false;
			bool sawLandedGoalDistance = false;
			bool sawSourceGap = false;

			foreach (PassMetric metric in run.Metrics.Entries)
			{
				if (metric.PassName != "Locator Correction")
				{
					continue;
				}

				if (metric.Label == "hand.Solved" && metric.Value == 1f)
				{
					sawSolved = true;
				}

				if (metric.Label == "hand.Envelope" && metric.Value == 1f)
				{
					sawFullEnvelope = true;
				}

				if (metric.Label == "hand.GoalDistance"
					&& metric.Value <= LANDING_TOLERANCE)
				{
					sawLandedGoalDistance = true;
				}

				// The orbiting source hand stays ~0.9 below the belt.
				if (metric.Label == "hand.SourceLocatorDistance"
					&& metric.Value > 0.5f)
				{
					sawSourceGap = true;
				}
			}

			Assert.IsTrue(sawSolved,
				"the pass must report its solves");
			Assert.IsTrue(sawFullEnvelope,
				"the pass must report the full envelope inside the window");
			Assert.IsTrue(sawLandedGoalDistance,
				"the pass must report the landed goal distance");
			Assert.IsTrue(sawSourceGap,
				"the pass must report the source tracking locator's world " +
				"gap to the target locator");
		}

		[Test]
		public void IsDeterministicAcrossRuns()
		{
			Run first = RunCorrection(true);
			Run second = RunCorrection(true);

			for (int f = 0; f < first.HandLocals.Length; f++)
			{
				Assert.IsTrue(
					NumericsHelpers.EqualsExact(
						first.HandLocals[f],
						second.HandLocals[f]),
					$"determinism: hand local rotation, frame {f}");

				Assert.IsTrue(
					NumericsHelpers.EqualsExact(
						first.HandWorlds[f],
						second.HandWorlds[f]),
					$"determinism: hand world position, frame {f}");
			}
		}
	}
}
