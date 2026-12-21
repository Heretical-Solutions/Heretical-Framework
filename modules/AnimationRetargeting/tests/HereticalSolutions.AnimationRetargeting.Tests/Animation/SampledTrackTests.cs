using System;
using System.Numerics;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Animation
{
	[TestFixture]
	public class SampledTrackTests
	{
		private const float TOLERANCE = 1e-5f;

		private const float ROUND_TRIP_TOLERANCE = 1e-4f;

		/// <summary>
		/// Fake in-test sampler: scripts the spine to rotate linearly around
		/// Z (0 → max angle over the duration) while the root translates
		/// linearly along +X. All other bones keep the rest pose (the record
		/// path seeds the pose from the skeleton's rest).
		/// </summary>
		private sealed class ScriptedSampler : IAnimationSampler
		{
			private readonly float _maxAngle;

			public ScriptedSampler(float duration, float frameRate, float maxAngle)
			{
				Duration = duration;
				FrameRate = frameRate;
				_maxAngle = maxAngle;
			}

			public float Duration { get; }

			public float FrameRate { get; }

			public void Sample(float time, SkeletonModel skeleton, PoseState target)
			{
				float u = Duration > 0f ? time / Duration : 0f;

				// Spine: linear Z rotation.
				int spine = skeleton.IndexOf("spine");

				if (spine >= 0)
				{
					BonePose pose = target.Local[spine];

					pose.LocalRotation = Quaternion.CreateFromAxisAngle(
						Vector3.UnitZ,
						_maxAngle * u);

					target.SetLocal(spine, pose);
				}

				// Root: linear X translation.
				int root = skeleton.IndexOf("root");

				if (root >= 0)
				{
					BonePose pose = target.Local[root];

					pose.LocalPosition = new Vector3(
						skeleton.Bones[root].RestLocalPosition.X + u * 2f,
						pose.LocalPosition.Y,
						pose.LocalPosition.Z);

					target.SetLocal(root, pose);
				}
			}

			public void Dispose()
			{
			}
		}

		private static BoneDefinition Bone(
			string id,
			int parentIndex,
			Vector3 restLocalPosition)
		{
			return new BoneDefinition
			{
				Id = id,
				Name = id,
				ParentIndex = parentIndex,
				RestLocalPosition = restLocalPosition,
				RestLocalRotation = Quaternion.Identity,
				RestLocalScale = Vector3.One,
				Role = BoneRole.Deforming,
				RetargetEnabled = true
			};
		}

		/// <summary>
		/// root (origin) → spine (+Y 1) → head (+Y 1).
		/// </summary>
		private static SkeletonModel BuildChain()
		{
			var factory = new SkeletonFactory();

			var bones = new[]
			{
				Bone("root", -1, Vector3.Zero),
				Bone("spine", 0, new Vector3(0f, 1f, 0f)),
				Bone("head", 1, new Vector3(0f, 1f, 0f))
			};

			return factory.Create(bones, "root");
		}

		[Test]
		public void Record_FrameCountAndTimes_AreCorrect()
		{
			SkeletonModel skeleton = BuildChain();

			// Duration 1.0 s at 30 fps: ceil(1.0 * 30) + 1 = 31 frames.
			var sampler = new ScriptedSampler(1.0f, 30f, MathF.PI / 2f);

			SampledTrack track = SampledTrack.Record(sampler, skeleton, 30f);

			Assert.AreEqual(31, track.Frames.Length);
			Assert.AreEqual(30f, track.FrameRate, TOLERANCE);
			Assert.AreEqual(1.0f, track.Duration, TOLERANCE);

			for (int f = 0; f < track.Frames.Length; f++)
			{
				Assert.AreEqual(
					skeleton.BoneCount,
					track.Frames[f].Length,
					$"Frame {f} bone count");
			}

			// First frame: zero rotation / rest root position.
			Assert.AreEqual(
				1f,
				MathF.Abs(Quaternion.Dot(
					Quaternion.Identity,
					track.Frames[0][1].LocalRotation)),
				TOLERANCE,
				"Frame 0 spine rotation");

			Assert.AreEqual(
				0f, track.Frames[0][0].LocalPosition.X, TOLERANCE, "Frame 0 root X");

			// Last frame: full 90° rotation; root moved by 2 in X.
			Assert.AreEqual(
				MathF.Abs(Quaternion.Dot(
					Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f),
					track.Frames[30][1].LocalRotation)),
				1f,
				TOLERANCE,
				"Last frame spine rotation");

			Assert.AreEqual(
				2f, track.Frames[30][0].LocalPosition.X, TOLERANCE, "Last frame root X");

			// Mid frame (t = 15/30 = 0.5): half the angle (45°).
			Quaternion expectedMid = Quaternion.CreateFromAxisAngle(
				Vector3.UnitZ,
				MathF.PI / 4f);

			Assert.AreEqual(
				1f,
				MathF.Abs(Quaternion.Dot(
					expectedMid,
					track.Frames[15][1].LocalRotation)),
				TOLERANCE,
				"Mid frame spine rotation");

			Assert.AreEqual(
				1f, track.Frames[15][0].LocalPosition.X, TOLERANCE, "Mid frame root X");
		}

		[Test]
		public void Record_NonIntegralFrameCount_CoversDurationEndpoint()
		{
			SkeletonModel skeleton = BuildChain();

			// Duration 0.5 s at 30 fps: ceil(15) + 1 = 16 frames; frame 15
			// time = 0.5 exactly.
			var sampler = new ScriptedSampler(0.5f, 30f, MathF.PI / 2f);

			SampledTrack track = SampledTrack.Record(sampler, skeleton, 30f);

			Assert.AreEqual(16, track.Frames.Length);

			Assert.AreEqual(
				1f,
				MathF.Abs(Quaternion.Dot(
					Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f),
					track.Frames[15][1].LocalRotation)),
				TOLERANCE,
				"Last frame must sit at the clip duration");

			// Duration 0.55 s at 30 fps: ceil(16.5) + 1 = 18 frames; the last
			// frame time is clamped to the duration (frame 17 → 0.55, not
			// 17/30 = 0.5666…).
			var oddSampler = new ScriptedSampler(0.55f, 30f, MathF.PI / 2f);

			SampledTrack oddTrack = SampledTrack.Record(oddSampler, skeleton, 30f);

			Assert.AreEqual(18, oddTrack.Frames.Length);

			Assert.AreEqual(
				1f,
				MathF.Abs(Quaternion.Dot(
					Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f),
					oddTrack.Frames[17][1].LocalRotation)),
				TOLERANCE,
				"Last frame must be clamped to the clip duration");

			// Second-to-last frame (16/30 s) is not the endpoint.
			float expected16 = (16f / 30f) / 0.55f * (MathF.PI / 2f);

			Assert.AreEqual(
				1f,
				MathF.Abs(Quaternion.Dot(
					Quaternion.CreateFromAxisAngle(Vector3.UnitZ, expected16),
					oddTrack.Frames[16][1].LocalRotation)),
				TOLERANCE,
				"Frame 16 rotation");
		}

		[Test]
		public void Converter_TrackToClipToTrack_RoundTripsPoses()
		{
			SkeletonModel skeleton = BuildChain();

			var sampler = new ScriptedSampler(1.0f, 30f, MathF.PI / 2f);

			SampledTrack source = SampledTrack.Record(sampler, skeleton, 30f);

			AnimationClipData clip = SampledTrackConverter.ToClipData(
				source,
				skeleton,
				"roundTrip");

			Assert.AreEqual("roundTrip", clip.Name);
			Assert.AreEqual(30f, clip.FrameRate, TOLERANCE);
			Assert.AreEqual(1.0f, clip.Duration, TOLERANCE);
			Assert.AreEqual(skeleton.BoneCount * 3, clip.Channels.Length);

			SampledTrack result = SampledTrackConverter.FromClipData(
				clip,
				skeleton,
				30f);

			Assert.AreEqual(source.Frames.Length, result.Frames.Length);

			for (int f = 0; f < source.Frames.Length; f++)
			{
				for (int b = 0; b < skeleton.BoneCount; b++)
				{
					BonePose expected = source.Frames[f][b];
					BonePose actual = result.Frames[f][b];

					Assert.AreEqual(
						expected.LocalPosition.X, actual.LocalPosition.X,
						ROUND_TRIP_TOLERANCE, $"frame {f} bone {b} pos X");
					Assert.AreEqual(
						expected.LocalPosition.Y, actual.LocalPosition.Y,
						ROUND_TRIP_TOLERANCE, $"frame {f} bone {b} pos Y");
					Assert.AreEqual(
						expected.LocalPosition.Z, actual.LocalPosition.Z,
						ROUND_TRIP_TOLERANCE, $"frame {f} bone {b} pos Z");

					// Sign-agnostic quaternion comparison.
					Assert.AreEqual(
						1f,
						MathF.Abs(Quaternion.Dot(
							expected.LocalRotation,
							actual.LocalRotation)),
						ROUND_TRIP_TOLERANCE,
						$"frame {f} bone {b} rotation");

					Assert.AreEqual(
						expected.LocalScale.X, actual.LocalScale.X,
						ROUND_TRIP_TOLERANCE, $"frame {f} bone {b} scale X");
					Assert.AreEqual(
						expected.LocalScale.Y, actual.LocalScale.Y,
						ROUND_TRIP_TOLERANCE, $"frame {f} bone {b} scale Y");
					Assert.AreEqual(
						expected.LocalScale.Z, actual.LocalScale.Z,
						ROUND_TRIP_TOLERANCE, $"frame {f} bone {b} scale Z");
				}
			}
		}

		[Test]
		public void ToClipData_EnforcesQuaternionContinuity()
		{
			SkeletonModel skeleton = BuildChain();

			// Hand-build a track whose spine rotation alternates quaternion
			// hemisphere across frames.
			var frames = new BonePose[4][];

			for (int f = 0; f < 4; f++)
			{
				frames[f] = new BonePose[skeleton.BoneCount];

				for (int b = 0; b < skeleton.BoneCount; b++)
				{
					frames[f][b] = BonePose.Default;
				}
			}

			Quaternion halfTurn = Quaternion.CreateFromAxisAngle(
				Vector3.UnitZ,
				MathF.PI / 2f);

			Quaternion negated = new Quaternion(
				-halfTurn.X, -halfTurn.Y, -halfTurn.Z, -halfTurn.W);

			frames[0][1].LocalRotation = Quaternion.Identity;
			frames[1][1].LocalRotation = negated;
			frames[2][1].LocalRotation = Quaternion.Identity;
			frames[3][1].LocalRotation = negated;

			var track = new SampledTrack
			{
				FrameRate = 30f,
				Duration = 0.1f,
				Frames = frames
			};

			AnimationClipData clip = SampledTrackConverter.ToClipData(
				track,
				skeleton,
				"continuity");

			// Spine rotation channel = bone 1, slot 1.
			QuatCurve rotationCurve = clip.Channels[1 * 3 + 1].Quat;

			for (int k = 1; k < rotationCurve.KeyCount; k++)
			{
				float dot = Quaternion.Dot(
					rotationCurve.GetKey(k - 1).Value,
					rotationCurve.GetKey(k).Value);

				Assert.GreaterOrEqual(dot, 0f, $"key pair {k - 1}/{k}");
			}
		}

		[Test]
		public void FromClipData_MissingChannels_KeepRestPose()
		{
			SkeletonModel skeleton = BuildChain();

			// Clip animates ONLY the spine rotation; root and head have no
			// channels at all.
			var rotationCurve = new QuatCurve();
			rotationCurve.AddKey(QuatKey.Auto(0f, Quaternion.Identity));
			rotationCurve.AddKey(QuatKey.Auto(1f,
				Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f)));

			var clip = new AnimationClipData
			{
				Name = "partial",
				FrameRate = 30f,
				Duration = 1f,
				Channels = new[]
				{
					new AnimationChannel
					{
						Binding = new ChannelBinding(
							"spine",
							EChannelProperty.LocalRotation),
						Quat = rotationCurve
					}
				}
			};

			SampledTrack track = SampledTrackConverter.FromClipData(
				clip,
				skeleton,
				30f);

			for (int f = 0; f < track.Frames.Length; f++)
			{
				// Root and head keep their rest pose on every frame.
				for (int b = 0; b < skeleton.BoneCount; b++)
				{
					if (b == 1)
					{
						continue; // spine is animated
					}

					Assert.AreEqual(
						skeleton.Bones[b].RestLocalPosition.X,
						track.Frames[f][b].LocalPosition.X,
						TOLERANCE, $"frame {f} bone {b} rest pos X");

					Assert.AreEqual(
						1f,
						MathF.Abs(Quaternion.Dot(
							skeleton.Bones[b].RestLocalRotation,
							track.Frames[f][b].LocalRotation)),
						TOLERANCE, $"frame {f} bone {b} rest rotation");
				}
			}

			// The spine itself is animated (endpoint check).
			Assert.AreEqual(
				1f,
				MathF.Abs(Quaternion.Dot(
					Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f),
					track.Frames[track.Frames.Length - 1][1].LocalRotation)),
				TOLERANCE,
				"Spine endpoint rotation");

			// Channels for unknown target ids must be ignored.
			var clipWithUnknown = new AnimationClipData
			{
				Name = "unknownTarget",
				FrameRate = 30f,
				Duration = 1f,
				Channels = new[]
				{
					new AnimationChannel
					{
						Binding = new ChannelBinding(
							"notABone",
							EChannelProperty.LocalPosition),
						Vec3 = new Vec3Curve()
					}
				}
			};

			SampledTrack ignored = SampledTrackConverter.FromClipData(
				clipWithUnknown,
				skeleton,
				30f);

			Assert.AreEqual(
				skeleton.Bones[0].RestLocalPosition.X,
				ignored.Frames[0][0].LocalPosition.X,
				TOLERANCE,
				"Unknown channel target must be skipped");
		}

		[Test]
		public void Record_InvalidArguments_Throw()
		{
			SkeletonModel skeleton = BuildChain();

			var sampler = new ScriptedSampler(1f, 30f, 1f);

			Assert.Throws<ArgumentNullException>(
				() => SampledTrack.Record(null, skeleton, 30f));

			Assert.Throws<ArgumentNullException>(
				() => SampledTrack.Record(sampler, null, 30f));

			Assert.Throws<ArgumentException>(
				() => SampledTrack.Record(sampler, skeleton, 0f));

			Assert.Throws<ArgumentException>(
				() => SampledTrack.Record(sampler, skeleton, -30f));
		}
	}
}
