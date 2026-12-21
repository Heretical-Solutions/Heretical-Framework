using System.Numerics;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Baking;
using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Skeleton;
using HereticalSolutions.AnimationRetargeting.Tests.Retargeting;

using HereticalSolutions.Math;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Baking
{
	/// <summary>
	/// Batch bake: two scripted source tracks × one mapping produce two
	/// clips and two validation reports; identical requests produce
	/// bit-identical clips.
	/// </summary>
	[TestFixture]
	public class BatchBakerTests
	{
		private const float TOLERANCE = 1e-4f;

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

		private static BoneMappingProfile BuildProfile()
		{
			return RetargetTestRigs.CreateProfile(
				RetargetTestRigs.Map("root", "pelvis"),
				RetargetTestRigs.Map("spine", "chest"));
		}

		private static BatchBakeRequest BuildRequest(
			SkeletonModel source,
			SkeletonModel target)
		{
			return new BatchBakeRequest
			{
				Samplers = new IAnimationSampler[]
				{
					new ScriptedRootYawSampler("root", 90f),
					new ScriptedRootYawSampler("root", 45f),
				},
				SourceSkeleton = source,
				TargetSkeleton = target,
				Profile = BuildProfile(),
				FrameRate = 30f,
				ClipNames = new[] { "clipA", "clipB" },
			};
		}

		#endregion

		[Test]
		public void BatchBake_TwoTracksOneMapping_ProducesTwoClipsAndTwoReports()
		{
			SkeletonModel source = BuildSource();
			SkeletonModel target = BuildTarget();

			AnimationClipData[] clips = BatchBaker.BatchBake(
				BuildRequest(source, target),
				out RetargetValidationReport[] reports);

			Assert.AreEqual(2, clips.Length);
			Assert.AreEqual(2, reports.Length);

			Assert.AreEqual("clipA", clips[0].Name);
			Assert.AreEqual("clipB", clips[1].Name);
			Assert.AreEqual("clipA", reports[0].ClipName);
			Assert.AreEqual("clipB", reports[1].ClipName);

			// Two target bones × three channels each.
			Assert.AreEqual(target.BoneCount * 3, clips[0].Channels.Length);

			// Both bakes are exact: full coverage, two mapped pairs, zero
			// transfer deviation.
			for (int i = 0; i < 2; i++)
			{
				Assert.AreEqual(100f, reports[i].CoveragePercent, TOLERANCE);
				Assert.AreEqual(2, reports[i].MappedPairCount);
				Assert.AreEqual(2, reports[i].FrameCount);
				Assert.AreEqual(0f, reports[i].AggregateRmsAngularDeviation,
					TOLERANCE);
				Assert.AreEqual(0f, reports[i].AggregateMaxAngularDeviation,
					TOLERANCE);
			}

			// The clips carry the scripted yaws: frame 1 pelvis local is
			// RotY(90°) in clip A and RotY(45°) in clip B.
			AssertFrame1PelvisYaw(clips[0], target, 90f);
			AssertFrame1PelvisYaw(clips[1], target, 45f);
		}

		[Test]
		public void BatchBake_SimpleSignature_ReturnsClips()
		{
			SkeletonModel source = BuildSource();
			SkeletonModel target = BuildTarget();

			AnimationClipData[] clips = BatchBaker.BatchBake(
				new IAnimationSampler[]
				{
					new ScriptedRootYawSampler("root", 90f),
					new ScriptedRootYawSampler("root", 45f),
				},
				source,
				target,
				BuildProfile(),
				null,
				null,
				30f);

			Assert.AreEqual(2, clips.Length);

			AssertFrame1PelvisYaw(clips[0], target, 90f);
			AssertFrame1PelvisYaw(clips[1], target, 45f);
		}

		[Test]
		public void BatchBake_SameRequestTwice_ProducesIdenticalChannels()
		{
			SkeletonModel source = BuildSource();
			SkeletonModel target = BuildTarget();

			AnimationClipData[] first = BatchBaker.BatchBake(
				BuildRequest(source, target),
				out _);

			AnimationClipData[] second = BatchBaker.BatchBake(
				BuildRequest(source, target),
				out _);

			Assert.AreEqual(first.Length, second.Length);

			for (int clip = 0; clip < first.Length; clip++)
			{
				AnimationChannel[] a = first[clip].Channels;
				AnimationChannel[] b = second[clip].Channels;

				Assert.AreEqual(a.Length, b.Length, $"Clip {clip} channels");

				for (int c = 0; c < a.Length; c++)
				{
					Assert.AreEqual(a[c].Binding.TargetId,
						b[c].Binding.TargetId, $"Clip {clip} channel {c}");

					if (a[c].Quat != null)
					{
						Assert.AreEqual(a[c].Quat.KeyCount,
							b[c].Quat.KeyCount);

						for (int k = 0; k < a[c].Quat.KeyCount; k++)
						{
							QuatKey ka = a[c].Quat.GetKey(k);
							QuatKey kb = b[c].Quat.GetKey(k);

							Assert.AreEqual(ka.Time, kb.Time);
							Assert.IsTrue(
								NumericsHelpers.EqualsExact(ka.Value, kb.Value),
								$"Clip {clip} channel {c} key {k}");
						}
					}

					if (a[c].Vec3 != null)
					{
						Assert.AreEqual(a[c].Vec3.KeyCount,
							b[c].Vec3.KeyCount);

						for (int k = 0; k < a[c].Vec3.KeyCount; k++)
						{
							Vec3Key ka = a[c].Vec3.GetKey(k);
							Vec3Key kb = b[c].Vec3.GetKey(k);

							Assert.AreEqual(ka.Time, kb.Time);
							Assert.IsTrue(
								NumericsHelpers.EqualsExact(ka.Value, kb.Value),
								$"Clip {clip} channel {c} key {k}");
						}
					}
				}
			}
		}

		[Test]
		public void BatchBake_InvalidRequests_Throw()
		{
			SkeletonModel source = BuildSource();
			SkeletonModel target = BuildTarget();

			Assert.Throws<System.ArgumentNullException>(
				() => BatchBaker.BatchBake(null, out _));

			BatchBakeRequest noSamplers = BuildRequest(source, target);
			noSamplers.Samplers = null;

			Assert.Throws<System.ArgumentNullException>(
				() => BatchBaker.BatchBake(noSamplers, out _));

			BatchBakeRequest badRate = BuildRequest(source, target);
			badRate.FrameRate = 0f;

			Assert.Throws<System.ArgumentException>(
				() => BatchBaker.BatchBake(badRate, out _));

			BatchBakeRequest nullSampler = BuildRequest(source, target);
			nullSampler.Samplers = new IAnimationSampler[] { null };

			Assert.Throws<System.ArgumentException>(
				() => BatchBaker.BatchBake(nullSampler, out _));
		}

		// Round-trips the clip through the converter and asserts the
		// frame-1 pelvis local rotation is the scripted yaw.
		private static void AssertFrame1PelvisYaw(
			AnimationClipData clip,
			SkeletonModel target,
			float yawDegrees)
		{
			SampledTrack roundTripped = SampledTrackConverter.FromClipData(
				clip, target, 30f);

			Assert.AreEqual(2, roundTripped.Frames.Length);

			int pelvis = target.IndexOf("pelvis");

			RetargetTestRigs.AssertRotation(
				RetargetTestRigs.RotY(yawDegrees),
				roundTripped.Frames[1][pelvis].LocalRotation,
				$"Frame 1 pelvis yaw {yawDegrees}°");
		}
	}
}
