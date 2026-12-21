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
	/// <see cref="AdditiveBake"/> additive identity and range extraction.
	/// </summary>
	[TestFixture]
	public class AdditiveBakeTests
	{
		private const float TOLERANCE = 1e-4f;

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
			// 3 frames @ 30fps: "arm" rotates 0° → 45° → 90° about X.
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

				track.Frames[f][rig.IndexOf("arm")].LocalRotation =
					RetargetTestRigs.RotX(45f * f);
			}

			return SampledTrackConverter.ToClipData(track, rig, "swing");
		}

		[Test]
		public void BakeAdditive_RecomposeOverReference_ReproducesOriginal()
		{
			SkeletonModel rig = BuildRig();

			AnimationClipData clip = BuildScriptedClip(rig);

			const float referenceTime = 0f;

			AnimationClipData additive =
				AdditiveBake.BakeAdditive(clip, referenceTime);

			Assert.IsTrue(additive.IsAdditive);
			Assert.AreEqual(referenceTime, additive.AdditiveReferenceTime);

			// Recompose: base = original clip at the reference time (a static
			// reference pose), additive layer at full weight, evaluated at a
			// mid-clip time.
			const float sampleTime = 1f / 30f;

			var layers = new[]
			{
				new BlendLayer(additive, sampleTime, 1f, true, null),
			};

			PoseAccumulator result = AdditiveBake.EvaluateToAccumulator(
				clip, referenceTime, layers);

			// Original (non-additive) value at the sample time.
			var direct = new PoseAccumulator();

			new ClipSampler().Sample(clip, sampleTime, direct);

			Quaternion expected = direct.Rotations["arm"];
			Quaternion actual = result.Rotations["arm"];

			float angle = RetargetTestRigs.AngleBetween(expected, actual);

			Assert.LessOrEqual(
				angle,
				TOLERANCE,
				$"Additive identity: recomposed 'arm' rotation must match the original (error {angle} rad).");
		}

		[Test]
		public void ExtractRange_ShiftsKeysAndKeepsBoundaryValues()
		{
			SkeletonModel rig = BuildRig();

			AnimationClipData clip = BuildScriptedClip(rig);

			AnimationClipData range = AdditiveBake.ExtractRange(
				clip, 1f / 30f, 2f / 30f, "swing_mid");

			Assert.AreEqual("swing_mid", range.Name);

			// Boundary exactness: value at range start == original at t0.
			var sampler = new ClipSampler();

			var atStart = new PoseAccumulator();
			var originalAtT0 = new PoseAccumulator();

			sampler.Sample(range, 0f, atStart);
			sampler.Sample(clip, 1f / 30f, originalAtT0);

			float angle = RetargetTestRigs.AngleBetween(
				atStart.Rotations["arm"],
				originalAtT0.Rotations["arm"]);

			Assert.LessOrEqual(
				angle,
				TOLERANCE,
				"Extracted range start must reproduce the original value at t0.");
		}
	}
}
