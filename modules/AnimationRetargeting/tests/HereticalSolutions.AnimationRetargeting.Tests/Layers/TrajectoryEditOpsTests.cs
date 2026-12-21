using System.Numerics;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Layers;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.AnimationRetargeting.Tests.Retargeting;

using HereticalSolutions.Math;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Layers
{
	/// <summary>
	/// <see cref="TrajectoryEditOps"/> data-level edit operations:
	/// world-space trajectory translation, swing-amplitude scaling, and
	/// timing warp on baked clip channels.
	/// </summary>
	[TestFixture]
	public class TrajectoryEditOpsTests
	{
		private const float TOLERANCE = 1e-4f;

		// Rig: root at origin → arm at (0,1,0) → hand at (0,2,0) (unit links,
		// identity rest). A scripted clip swings "arm" 0°→90° about X over
		// 3 frames @30fps and moves "root" along +X.
		private static SkeletonModel BuildRig()
		{
			return RetargetTestRigs.CreateRig(
				"root",
				RetargetTestRigs.Bone(
					"root", -1, Vector3.Zero, Quaternion.Identity),
				RetargetTestRigs.Bone(
					"arm", 0, new Vector3(0f, 1f, 0f), Quaternion.Identity),
				RetargetTestRigs.Bone(
					"hand", 1, new Vector3(0f, 1f, 0f), Quaternion.Identity));
		}

		private static AnimationClipData BuildScriptedClip(SkeletonModel rig)
		{
			var track = new SampledTrack
			{
				FrameRate = 30f,
				Duration = 2f / 30f,
				Frames = new BonePose[3][],
			};

			for (int f = 0; f < 3; f++)
			{
				track.Frames[f] = new BonePose[rig.BoneCount];

				for (int b = 0; b < rig.BoneCount; b++)
				{
					track.Frames[f][b] = new BonePose
					{
						LocalPosition = rig.Bones[b].RestLocalPosition,
						LocalRotation = rig.Bones[b].RestLocalRotation,
						LocalScale = rig.Bones[b].RestLocalScale,
					};
				}

				track.Frames[f][rig.IndexOf("root")].LocalPosition =
					new Vector3(0.25f * f, 0f, 0f);

				track.Frames[f][rig.IndexOf("arm")].LocalRotation =
					RetargetTestRigs.RotX(45f * f);
			}

			return SampledTrackConverter.ToClipData(track, rig, "swing");
		}

		private static Vector3 EvaluateWorldPosition(
			AnimationClipData clip,
			SkeletonModel rig,
			string boneId,
			float time)
		{
			var pose = new PoseState(rig);

			pose.CaptureRestFrom(rig);

			var sink = new PoseAccumulator();

			new ClipSampler().Sample(clip, time, sink);

			for (int b = 0; b < rig.BoneCount; b++)
			{
				BonePose bp = pose.Local[b];

				if (sink.Positions.TryGetValue(rig.Bones[b].Id, out Vector3 p))
				{
					bp.LocalPosition = p;
				}

				if (sink.Rotations.TryGetValue(rig.Bones[b].Id, out Quaternion q))
				{
					bp.LocalRotation = q;
				}

				pose.SetLocal(b, bp);
			}

			pose.EvaluateWorld();

			return pose.WorldPositions[rig.IndexOf(boneId)];
		}

		[Test]
		public void TranslateBoneTrajectory_ShiftsWorldTrajectoryByExactDelta()
		{
			SkeletonModel rig = BuildRig();

			AnimationClipData clip = BuildScriptedClip(rig);

			Vector3 before = EvaluateWorldPosition(clip, rig, "hand", 1f / 30f);

			Vector3 delta = new Vector3(0f, 0.5f, 0f);

			TrajectoryEditOps.TranslateBoneTrajectory(
				clip, rig, "hand", delta, 0f, 1f);

			Vector3 after = EvaluateWorldPosition(clip, rig, "hand", 1f / 30f);

			float error = Vector3.Distance(after, before + delta);

			Assert.LessOrEqual(
				error,
				TOLERANCE,
				$"Hand world position must shift by exactly the delta (error {error}).");
		}

		[Test]
		public void ScaleBoneSwing_TwoX_DoublesSwingDeviation()
		{
			SkeletonModel rig = BuildRig();

			AnimationClipData clip = BuildScriptedClip(rig);

			// Deviation at the last key before scaling: arm is RotX(90).
			const float t0 = 0f;
			const float t1 = 2f / 30f;

			TrajectoryEditOps.ScaleBoneSwing(
				clip, rig, "arm", 2f, t0, t1);

			// After 2× scaling, the last key should read RotX(180).
			var sink = new PoseAccumulator();

			new ClipSampler().Sample(clip, t1, sink);

			float angle = RetargetTestRigs.AngleBetween(
				RetargetTestRigs.RotX(180f),
				sink.Rotations["arm"]);

			Assert.LessOrEqual(
				angle,
				1e-3f,
				$"2× swing scale must double the deviation angle (error {NumericsHelpers.RadToDeg(angle)}°).");
		}

		[Test]
		public void ScaleBoneSwing_ZeroX_CollapsesToReference()
		{
			SkeletonModel rig = BuildRig();

			AnimationClipData clip = BuildScriptedClip(rig);

			TrajectoryEditOps.ScaleBoneSwing(
				clip, rig, "arm", 0f, 0f, 2f / 30f);

			var sink = new PoseAccumulator();

			new ClipSampler().Sample(clip, 2f / 30f, sink);

			float angle = RetargetTestRigs.AngleBetween(
				Quaternion.Identity,
				sink.Rotations["arm"]);

			Assert.LessOrEqual(angle, TOLERANCE, "0× scale must collapse to the reference pose.");
		}

		[Test]
		public void WarpBoneTiming_PreservesValuesAtMappedTimes()
		{
			SkeletonModel rig = BuildRig();

			AnimationClipData clip = BuildScriptedClip(rig);

			// Warp the second half [1/30, 2/30] to twice the duration.
			const float t0 = 1f / 30f;
			const float t1 = 2f / 30f;
			const float newT0 = t0;
			const float newT1 = 2f * t1 - t0;

			TrajectoryEditOps.WarpBoneTiming(clip, "arm", t0, t1, newT0, newT1);

			var sampler = new ClipSampler();

			var warpedMid = new PoseAccumulator();
			var originalMid = new PoseAccumulator();

			// Warp preserves values exactly at MAPPED KEY times (interior
			// Hermite shape legitimately changes when Auto tangents re-solve
			// after the time shift — only key correspondences are exact).
			// The range's end key t1 maps to newT1.
			float originalTime = t1;
			float warpedTime = newT1;

			sampler.Sample(clip, warpedTime, warpedMid);

			AnimationClipData pristine = BuildScriptedClip(rig);
			new ClipSampler().Sample(pristine, originalTime, originalMid);

			float angle = RetargetTestRigs.AngleBetween(
				warpedMid.Rotations["arm"],
				originalMid.Rotations["arm"]);

			Assert.LessOrEqual(
				angle,
				1e-4f,
				$"Warp must preserve values at mapped key times (error {angle} rad).");
		}

		[Test]
		public void Ops_AreDeterministic()
		{
			SkeletonModel rig = BuildRig();

			AnimationClipData a = BuildScriptedClip(rig);
			AnimationClipData b = BuildScriptedClip(rig);

			TrajectoryEditOps.TranslateBoneTrajectory(
				a, rig, "hand", new Vector3(0f, 0.25f, 0f), 0f, 1f);
			TrajectoryEditOps.TranslateBoneTrajectory(
				b, rig, "hand", new Vector3(0f, 0.25f, 0f), 0f, 1f);

			TrajectoryEditOps.ScaleBoneSwing(a, rig, "arm", 1.5f, 0f, 2f / 30f);
			TrajectoryEditOps.ScaleBoneSwing(b, rig, "arm", 1.5f, 0f, 2f / 30f);

			for (int i = 0; i < a.Channels.Length; i++)
			{
				AnimationChannel ca = a.Channels[i];
				AnimationChannel cb = b.Channels[i];

				Assert.AreEqual(ca.Binding.TargetId, cb.Binding.TargetId);

				if (ca.Vec3 != null)
				{
					for (int k = 0; k < ca.Vec3.KeyCount; k++)
					{
						Assert.IsTrue(
							NumericsHelpers.EqualsExact(
								ca.Vec3.GetKey(k).Value,
								cb.Vec3.GetKey(k).Value),
							$"Vec3 key {k} of '{ca.Binding.TargetId}'");
					}
				}

				if (ca.Quat != null)
				{
					for (int k = 0; k < ca.Quat.KeyCount; k++)
					{
						Assert.IsTrue(
							NumericsHelpers.EqualsExact(
								ca.Quat.GetKey(k).Value,
								cb.Quat.GetKey(k).Value),
							$"Quat key {k} of '{ca.Binding.TargetId}'");
					}
				}
			}
		}
	}
}
