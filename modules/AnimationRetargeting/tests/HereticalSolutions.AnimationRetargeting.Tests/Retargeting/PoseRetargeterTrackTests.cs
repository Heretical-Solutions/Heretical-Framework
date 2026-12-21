using System.Numerics;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.Math;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Retargeting
{
	/// <summary>
	/// Whole-track retargeting: a scripted 2-frame source track is baked
	/// into an <see cref="AnimationClipData"/> and round-tripped through
	/// <see cref="SampledTrackConverter"/>; determinism: the same track
	/// retargeted twice produces identical channels.
	/// </summary>
	[TestFixture]
	public class PoseRetargeterTrackTests
	{
		private const float ROUND_TRIP_TOLERANCE = 1e-4f;

		// Source: root (origin) → spine (+Y 1). Target: pelvis → chest.
		// 30 fps, 2 frames (0 and 1/30 s): frame 0 is the rest pose, frame
		// 1 yaws the root 90° about Y.
		private static SampledTrack BuildScriptedTrack(
			SkeletonModel source)
		{
			BonePose[] rest = RetargetTestRigs.RestPose(source).Local;

			var frame0 = new BonePose[source.BoneCount];
			var frame1 = new BonePose[source.BoneCount];

			System.Array.Copy(rest, frame0, source.BoneCount);
			System.Array.Copy(rest, frame1, source.BoneCount);

			frame1[0].LocalRotation = RetargetTestRigs.RotY(90f);

			return new SampledTrack
			{
				FrameRate = 30f,
				Duration = 1f / 30f,
				Frames = new[] { frame0, frame1 }
			};
		}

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

		private static AnimationClipData BakeClip(
			SampledTrack track, SkeletonModel source, SkeletonModel target)
		{
			PoseState sourcePose = RetargetTestRigs.RestPose(source);
			PoseState targetPose = RetargetTestRigs.RestPose(target);

			RetargetContext ctx = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, BuildProfile());

			return new PoseRetargeter().RetargetTrack(track, ctx, "baked");
		}

		[Test]
		public void RetargetTrack_ChannelsEvaluateToRetargetedLocals()
		{
			SkeletonModel source = BuildSource();
			SkeletonModel target = BuildTarget();

			SampledTrack track = BuildScriptedTrack(source);

			AnimationClipData clip = BakeClip(track, source, target);

			Assert.AreEqual("baked", clip.Name);
			Assert.AreEqual(30f, clip.FrameRate, RetargetTestRigs.TOLERANCE);
			Assert.AreEqual(1f / 30f, clip.Duration,
				RetargetTestRigs.TOLERANCE);

			// Two bones × three channels (position, rotation, scale).
			Assert.AreEqual(target.BoneCount * 3, clip.Channels.Length);

			// Round-trip through the converter: evaluating the channels at
			// the frame times must reproduce the retargeted locals.
			SampledTrack roundTripped = SampledTrackConverter.FromClipData(
				clip, target, 30f);

			Assert.AreEqual(2, roundTripped.Frames.Length);

			int pelvis = target.IndexOf("pelvis");
			int chest = target.IndexOf("chest");

			// Frame 0: the rest pose.
			RetargetTestRigs.AssertRotation(
				Quaternion.Identity,
				roundTripped.Frames[0][pelvis].LocalRotation,
				"Frame 0 pelvis local rotation");
			RetargetTestRigs.AssertRotation(
				Quaternion.Identity,
				roundTripped.Frames[0][chest].LocalRotation,
				"Frame 0 chest local rotation");

			// Frame 1: the yaw transferred onto the pelvis; the chest
			// follows (identity local, world yawed by the parent).
			RetargetTestRigs.AssertRotation(
				RetargetTestRigs.RotY(90f),
				roundTripped.Frames[1][pelvis].LocalRotation,
				"Frame 1 pelvis local rotation");
			RetargetTestRigs.AssertRotation(
				Quaternion.Identity,
				roundTripped.Frames[1][chest].LocalRotation,
				"Frame 1 chest local rotation");

			RetargetTestRigs.AssertVector(
				new Vector3(0f, 1f, 0f),
				roundTripped.Frames[1][chest].LocalPosition,
				"Frame 1 chest local position (rest)",
				ROUND_TRIP_TOLERANCE);
		}

		[Test]
		public void RetargetTrack_SameTrackTwice_ProducesIdenticalChannels()
		{
			SkeletonModel source = BuildSource();
			SkeletonModel target = BuildTarget();

			SampledTrack track = BuildScriptedTrack(source);

			AnimationClipData first = BakeClip(track, source, target);
			AnimationClipData second = BakeClip(track, source, target);

			Assert.AreEqual(first.Channels.Length, second.Channels.Length);

			for (int c = 0; c < first.Channels.Length; c++)
			{
				AnimationChannel a = first.Channels[c];
				AnimationChannel b = second.Channels[c];

				Assert.AreEqual(a.Binding.TargetId, b.Binding.TargetId,
					$"Channel {c} target");
				Assert.AreEqual(a.Binding.Property, b.Binding.Property,
					$"Channel {c} property");

				if (a.Vec3 != null)
				{
					Assert.AreEqual(a.Vec3.KeyCount, b.Vec3.KeyCount,
						$"Channel {c} key count");

					for (int k = 0; k < a.Vec3.KeyCount; k++)
					{
						Vec3Key ka = a.Vec3.GetKey(k);
						Vec3Key kb = b.Vec3.GetKey(k);

						Assert.AreEqual(ka.Time, kb.Time,
							$"Channel {c} key {k} time");
						Assert.IsTrue(
							NumericsHelpers.EqualsExact(ka.Value, kb.Value),
							$"Channel {c} key {k} value");
					}
				}

				if (a.Quat != null)
				{
					Assert.AreEqual(a.Quat.KeyCount, b.Quat.KeyCount,
						$"Channel {c} key count");

					for (int k = 0; k < a.Quat.KeyCount; k++)
					{
						QuatKey ka = a.Quat.GetKey(k);
						QuatKey kb = b.Quat.GetKey(k);

						Assert.AreEqual(ka.Time, kb.Time,
							$"Channel {c} key {k} time");
						Assert.IsTrue(
							NumericsHelpers.EqualsExact(ka.Value, kb.Value),
							$"Channel {c} key {k} value");
					}
				}
			}
		}

		[Test]
		public void RetargetTrack_NullArguments_Throw()
		{
			SkeletonModel source = BuildSource();
			SkeletonModel target = BuildTarget();

			SampledTrack track = BuildScriptedTrack(source);

			PoseState sourcePose = RetargetTestRigs.RestPose(source);
			PoseState targetPose = RetargetTestRigs.RestPose(target);

			RetargetContext ctx = RetargetTestRigs.CreateContext(
				source, sourcePose, target, targetPose, BuildProfile());

			var retargeter = new PoseRetargeter();

			Assert.Throws<System.ArgumentNullException>(
				() => retargeter.RetargetTrack(null, ctx));
			Assert.Throws<System.ArgumentNullException>(
				() => retargeter.RetargetFrame(null));
		}
	}
}
