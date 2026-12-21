using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;

using NUnit.Framework;

namespace HereticalSolutions.Animation.Tests.Clips
{
	[TestFixture]
	public class ClipSamplerTests
	{
		private ClipSampler _sampler;

		[SetUp]
		public void SetUp()
		{
			_sampler = new ClipSampler();
		}

		#region Basic sampling

		[Test]
		public void Sample_CustomFloat_WritesExpectedValues_AtSeveralTimes()
		{
			// Linear 0 → 10 over [0, 2].
			AnimationClipData clip = ClipTestFixtures.MakeCustomFloatClip(
				"mat", "material.color.r",
				new[] { 0f, 2f },
				new[] { 0f, 10f });

			var sink = new RecordingSink();

			_sampler.Sample(clip, 0f, sink);
			Assert.AreEqual(0f, sink.GetCustomFloat("mat", "material.color.r"),
				SinkAssert.TOLERANCE);

			_sampler.Sample(clip, 1f, sink);
			Assert.AreEqual(5f, sink.GetCustomFloat("mat", "material.color.r"),
				SinkAssert.TOLERANCE);

			_sampler.Sample(clip, 2f, sink);
			Assert.AreEqual(10f, sink.GetCustomFloat("mat", "material.color.r"),
				SinkAssert.TOLERANCE);

			// Beyond the keyed range the curve clamps.
			_sampler.Sample(clip, 3f, sink);
			Assert.AreEqual(10f, sink.GetCustomFloat("mat", "material.color.r"),
				SinkAssert.TOLERANCE);
		}

		[Test]
		public void Sample_PositionScaleRotation_WriteExpectedValues()
		{
			var positionChannel = new AnimationChannel
			{
				Binding = new ChannelBinding("bone", EChannelProperty.LocalPosition),
				Vec3 = new Vec3Curve(),
			};

			positionChannel.Vec3.AddKey(Vec3Key.Auto(0f, Vector3.Zero));
			positionChannel.Vec3.AddKey(Vec3Key.Auto(1f, new Vector3(4f, 0f, 0f)));

			var scaleChannel = new AnimationChannel
			{
				Binding = new ChannelBinding("bone", EChannelProperty.LocalScale),
				Vec3 = new Vec3Curve(),
			};

			scaleChannel.Vec3.AddKey(Vec3Key.Auto(0f, Vector3.One));
			scaleChannel.Vec3.AddKey(Vec3Key.Auto(1f, new Vector3(1f, 3f, 1f)));

			var rotationChannel = new AnimationChannel
			{
				Binding = new ChannelBinding("bone", EChannelProperty.LocalRotation),
				Quat = new QuatCurve(),
			};

			rotationChannel.Quat.AddKey(QuatKey.Auto(0f, Quaternion.Identity));
			rotationChannel.Quat.AddKey(QuatKey.Auto(1f,
				Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2f)));

			CurveContinuity.EnforceQuaternionNeighborhood(rotationChannel.Quat);

			var clip = new AnimationClipData
			{
				Name = "multi",
				Duration = 1f,
				Channels = new[] { positionChannel, scaleChannel, rotationChannel },
			};

			var sink = new RecordingSink();

			_sampler.Sample(clip, 0.5f, sink);

			SinkAssert.Vec3(new Vector3(2f, 0f, 0f), sink.GetPosition("bone"));
			SinkAssert.Vec3(new Vector3(1f, 2f, 1f), sink.GetScale("bone"));
			SinkAssert.Quat(
				Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 4f),
				sink.GetRotation("bone"));
		}

		[Test]
		public void Sample_DisabledChannel_IsSkipped()
		{
			AnimationClipData clip = ClipTestFixtures.MakeCustomFloatClip(
				"mat", "material.color.r",
				new[] { 0f, 1f },
				new[] { 0f, 1f });

			clip.Channels[0].Enabled = false;

			var sink = new RecordingSink();

			_sampler.Sample(clip, 0.5f, sink);

			Assert.AreEqual(0, sink.CustomFloatWrites);
			Assert.IsFalse(sink.HasCustomFloat("mat", "material.color.r"));
		}

		[Test]
		public void Sample_MaskedOutChannel_IsSkipped()
		{
			AnimationClipData clipA = ClipTestFixtures.MakeCustomFloatClip(
				"a", "p", new[] { 0f, 1f }, new[] { 0f, 1f });
			AnimationClipData clipB = ClipTestFixtures.MakeCustomFloatClip(
				"b", "p", new[] { 0f, 1f }, new[] { 0f, 2f });

			var clip = new AnimationClipData
			{
				Name = "two-targets",
				Duration = 1f,
				Channels = new[] { clipA.Channels[0], clipB.Channels[0] },
			};

			var mask = new ChannelMask
			{
				TargetIds = new HashSet<string> { "a" },
			};

			var sink = new RecordingSink();

			_sampler.Sample(clip, 0.5f, sink, mask);

			Assert.IsTrue(sink.HasCustomFloat("a", "p"));
			Assert.IsFalse(sink.HasCustomFloat("b", "p"));
			Assert.AreEqual(1, sink.CustomFloatWrites);
		}

		[Test]
		public void Sample_NullMask_PassesAllChannels()
		{
			AnimationClipData clipA = ClipTestFixtures.MakeCustomFloatClip(
				"a", "p", new[] { 0f, 1f }, new[] { 0f, 1f });
			AnimationClipData clipB = ClipTestFixtures.MakeCustomFloatClip(
				"b", "p", new[] { 0f, 1f }, new[] { 0f, 2f });

			var clip = new AnimationClipData
			{
				Name = "two-targets",
				Duration = 1f,
				Channels = new[] { clipA.Channels[0], clipB.Channels[0] },
			};

			var sink = new RecordingSink();

			_sampler.Sample(clip, 0.5f, sink);

			Assert.IsTrue(sink.HasCustomFloat("a", "p"));
			Assert.IsTrue(sink.HasCustomFloat("b", "p"));
		}

		#endregion

		#region Weighted sampling

		[Test]
		public void Sample_WeightHalf_BlendsFromSinkCurrentValue()
		{
			AnimationClipData clip = ClipTestFixtures.MakeCustomFloatClip(
				"mat", "p",
				new[] { 0f, 1f },
				new[] { 0f, 10f });

			var sink = new RecordingSink();

			// Seed a "current" value of 0 at t=0 (clip value there is 0).
			_sampler.Sample(clip, 0f, sink);

			// At t=1 the clip value is 10; weight 0.5 blends from the
			// sink's current value (0) → 5.
			_sampler.Sample(clip, 1f, sink, null, 0.5f);

			Assert.AreEqual(5f, sink.GetCustomFloat("mat", "p"),
				SinkAssert.TOLERANCE);

			// Blending again halves the remaining distance → 7.5.
			_sampler.Sample(clip, 1f, sink, null, 0.5f);

			Assert.AreEqual(7.5f, sink.GetCustomFloat("mat", "p"),
				SinkAssert.TOLERANCE);
		}

		[Test]
		public void Sample_WeightHalf_BlendsRotationFromCurrent()
		{
			AnimationClipData clip = ClipTestFixtures.MakeRotationClip(
				"bone",
				new[] { 0f },
				new[] { (Vector3.UnitX, 90f) });

			var sink = new RecordingSink();

			// Seed identity as the current rotation.
			sink.SetLocalRotation("bone", Quaternion.Identity);

			_sampler.Sample(clip, 0f, sink, null, 0.5f);

			SinkAssert.Quat(
				Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 4f),
				sink.GetRotation("bone"));
		}

		[Test]
		public void Sample_WeightOnUntrackedSink_WritesFullValue()
		{
			AnimationClipData clip = ClipTestFixtures.MakeCustomFloatClip(
				"mat", "p",
				new[] { 0f, 1f },
				new[] { 0f, 10f });

			// A sink whose getters always return false.
			var sink = new RecordingSink { GettersFail = true };

			_sampler.Sample(clip, 1f, sink, null, 0.5f);

			Assert.AreEqual(10f, sink.GetCustomFloat("mat", "p"),
				SinkAssert.TOLERANCE);
		}

		[Test]
		public void Sample_WeightOne_WritesFullValue()
		{
			AnimationClipData clip = ClipTestFixtures.MakeCustomFloatClip(
				"mat", "p",
				new[] { 0f, 1f },
				new[] { 0f, 10f });

			var sink = new RecordingSink();

			// Seed a current value of 3 (clip value 3 at t=0.3).
			_sampler.Sample(clip, 0.3f, sink);

			_sampler.Sample(clip, 1f, sink, null, 1f);

			Assert.AreEqual(10f, sink.GetCustomFloat("mat", "p"),
				SinkAssert.TOLERANCE);
		}

		#endregion

		#region Wrap

		[Test]
		public void Sample_ClipWrapLoop_WrapsTime()
		{
			AnimationClipData clip = ClipTestFixtures.MakeCustomFloatClip(
				"mat", "p",
				new[] { 0f, 1f },
				new[] { 0f, 10f },
				duration: 1f);

			clip.Wrap = ECurveWrap.Loop;

			var sink = new RecordingSink();

			// t=2.5 wraps to 0.5 → 5.
			_sampler.Sample(clip, 2.5f, sink);

			Assert.AreEqual(5f, sink.GetCustomFloat("mat", "p"),
				SinkAssert.TOLERANCE);
		}

		[Test]
		public void Sample_ClipWrapClamp_ClampsTime()
		{
			AnimationClipData clip = ClipTestFixtures.MakeCustomFloatClip(
				"mat", "p",
				new[] { 0f, 1f },
				new[] { 0f, 10f },
				duration: 1f);

			clip.Wrap = ECurveWrap.Clamp;

			var sink = new RecordingSink();

			_sampler.Sample(clip, 2.5f, sink);

			Assert.AreEqual(10f, sink.GetCustomFloat("mat", "p"),
				SinkAssert.TOLERANCE);

			_sampler.Sample(clip, -5f, sink);

			Assert.AreEqual(0f, sink.GetCustomFloat("mat", "p"),
				SinkAssert.TOLERANCE);
		}

		#endregion

		#region Events

		[Test]
		public void GetEventsBetween_OpenAtT0_ClosedAtT1()
		{
			var clip = new AnimationClipData
			{
				Name = "events",
				Duration = 1f,
				Events = new[]
				{
					new ClipEvent(0.25f, "early"),
					new ClipEvent(0.5f, "mid"),
					new ClipEvent(0.75f, "late"),
				},
			};

			// (0.25, 0.75]: mid and late, not early.
			IReadOnlyList<ClipEvent> crossed =
				_sampler.GetEventsBetween(clip, 0.25f, 0.75f, loop: false);

			Assert.AreEqual(2, crossed.Count);
			Assert.AreEqual("mid", crossed[0].Id);
			Assert.AreEqual("late", crossed[1].Id);
		}

		[Test]
		public void GetEventsBetween_NoCrossing_Empty()
		{
			var clip = new AnimationClipData
			{
				Name = "events",
				Duration = 1f,
				Events = new[] { new ClipEvent(0.5f, "mid") },
			};

			IReadOnlyList<ClipEvent> crossed =
				_sampler.GetEventsBetween(clip, 0.6f, 0.9f, loop: false);

			Assert.AreEqual(0, crossed.Count);
		}

		[Test]
		public void GetEventsBetween_Loop_ReportsAcrossWrap()
		{
			var clip = new AnimationClipData
			{
				Name = "events",
				Duration = 1f,
				Events = new[]
				{
					new ClipEvent(0.25f, "early"),
					new ClipEvent(0.75f, "late"),
				},
			};

			// From 0.5 to 1.25: late (0.75), then wrapped early (1.25).
			IReadOnlyList<ClipEvent> crossed =
				_sampler.GetEventsBetween(clip, 0.5f, 1.25f, loop: true);

			Assert.AreEqual(2, crossed.Count);
			Assert.AreEqual("late", crossed[0].Id);
			Assert.AreEqual("early", crossed[1].Id);
		}

		[Test]
		public void GetEventsBetween_Loop_ReportsMultipleLaps()
		{
			var clip = new AnimationClipData
			{
				Name = "events",
				Duration = 1f,
				Events = new[] { new ClipEvent(0.25f, "tick") },
			};

			// From 0.1 to 2.5: ticks at 0.25, 1.25, 2.25 (not 3.25;
			// 2.5 exclusive boundary… 2.25 ≤ 2.5 included).
			IReadOnlyList<ClipEvent> crossed =
				_sampler.GetEventsBetween(clip, 0.1f, 2.5f, loop: true);

			Assert.AreEqual(3, crossed.Count);
			Assert.AreEqual("tick", crossed[0].Id);
			Assert.AreEqual("tick", crossed[1].Id);
			Assert.AreEqual("tick", crossed[2].Id);
		}

		#endregion

		#region Determinism

		[Test]
		public void Sample_SameClipTwice_IdenticalSinkState()
		{
			AnimationClipData clip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f, 1f },
				new[] { Vector3.Zero, new Vector3(1f, 2f, 3f) });

			var sinkA = new RecordingSink();
			var sinkB = new RecordingSink();

			_sampler.Sample(clip, 0.4f, sinkA);
			_sampler.Sample(clip, 0.4f, sinkB);

			SinkAssert.Vec3(sinkA.GetPosition("bone"), sinkB.GetPosition("bone"));
			Assert.AreEqual(sinkA.PositionWrites, sinkB.PositionWrites);
		}

		#endregion
	}
}
