using System.Numerics;

using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;
using HereticalSolutions.Animation.Timelines;

using NUnit.Framework;

namespace HereticalSolutions.Animation.Tests.Timelines
{
	[TestFixture]
	public class TimelineTimingTests
	{
		[Test]
		public void Update_SamplesActiveRefAtMappedTime()
		{
			// Clip: x goes 0 → 4 over [0, 1]. Ref: Start 0.25, Offset 0.5,
			// Speed 2 → active interval [0.25, 0.75); at timeline time
			// 0.25 the clip-local time is 0.5 + (0.25 − 0.25) × 2 = 0.5
			// → x = 2.
			AnimationClipData clip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f, 1f },
				new[] { Vector3.Zero, new Vector3(4f, 0f, 0f) });

			var timeline = new TimelineData
			{
				Name = "timing",
				Duration = 4f,
				Tracks = new[]
				{
					new TimelineTrack
					{
						Clips = new[]
						{
							new TimelineClipRef
							{
								ClipId = "clip",
								Start = 0.25f,
								Offset = 0.5f,
								Speed = 2f,
							},
						},
					},
				},
			};

			var library = TimelineTestFixtures.MakeLibrary(("clip", clip));

			var sink = new RecordingSink();

			var instance = new TimelineInstance(timeline);

			instance.Update(0.25f, library, sink);

			SinkAssert.Vec3(new Vector3(2f, 0f, 0f), sink.GetPosition("bone"));
		}

		[Test]
		public void Update_RefOffset_MapsTimelineStartToClipLocalTime()
		{
			// Clip: x = t over [0, 2]. Ref with Offset 1: timeline 0 maps
			// to clip-local 1 (x = 1), timeline 0.5 maps to 1.5 (x = 1.5).
			AnimationClipData clip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f, 1f, 2f },
				new[]
				{
					Vector3.Zero,
					new Vector3(1f, 0f, 0f),
					new Vector3(2f, 0f, 0f),
				});

			var timeline = SingleRefTimeline(
				new TimelineClipRef { ClipId = "clip", Offset = 1f },
				duration: 4f);

			var library = TimelineTestFixtures.MakeLibrary(("clip", clip));

			var sink = new RecordingSink();

			var instance = new TimelineInstance(timeline);

			instance.Update(0f, library, sink);

			SinkAssert.Vec3(new Vector3(1f, 0f, 0f), sink.GetPosition("bone"));

			instance.Update(0.5f, library, sink);

			SinkAssert.Vec3(new Vector3(1.5f, 0f, 0f), sink.GetPosition("bone"));
		}

		[Test]
		public void Update_RefSpeed_RunsClipFasterAndShortensInterval()
		{
			// Clip: x = t over [0, 2]. Ref Speed 2 → active interval
			// [0, 1); at timeline 0.5 the clip-local time is 1 → x = 1.
			AnimationClipData clip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f, 2f },
				new[] { Vector3.Zero, new Vector3(2f, 0f, 0f) });

			var timeline = SingleRefTimeline(
				new TimelineClipRef { ClipId = "clip", Speed = 2f },
				duration: 4f);

			var library = TimelineTestFixtures.MakeLibrary(("clip", clip));

			var sink = new RecordingSink();

			var instance = new TimelineInstance(timeline);

			instance.Update(0.5f, library, sink);

			SinkAssert.Vec3(new Vector3(1f, 0f, 0f), sink.GetPosition("bone"));
		}

		[Test]
		public void Update_AfterIntervalEnd_SamplesNothing()
		{
			// Constant clip, active interval [0, 1). The second update
			// lands past the interval end: nothing is sampled.
			AnimationClipData clip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f },
				new[] { new Vector3(1f, 0f, 0f) },
				duration: 1f);

			var timeline = SingleRefTimeline(
				new TimelineClipRef { ClipId = "clip" },
				duration: 10f);

			var library = TimelineTestFixtures.MakeLibrary(("clip", clip));

			var sink = new RecordingSink();

			var instance = new TimelineInstance(timeline);

			instance.Update(0.5f, library, sink);

			Assert.AreEqual(1, sink.PositionWrites);

			instance.Update(1f, library, sink);

			Assert.AreEqual(1, sink.PositionWrites);
		}

		[Test]
		public void Update_ClampWrap_ClampsAtDurationAndStopsPlaying()
		{
			// Constant clip with an interval covering the whole timeline.
			AnimationClipData clip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f },
				new[] { new Vector3(1f, 0f, 0f) },
				duration: 2f);

			var timeline = SingleRefTimeline(
				new TimelineClipRef { ClipId = "clip" },
				duration: 1f);

			var library = TimelineTestFixtures.MakeLibrary(("clip", clip));

			var sink = new RecordingSink();

			var instance = new TimelineInstance(timeline);

			instance.Update(0.5f, library, sink);

			Assert.AreEqual(0.5f, instance.Time, SinkAssert.TOLERANCE);
			Assert.IsTrue(instance.Playing);

			// 0.5 + 0.6 = 1.1 ≥ Duration → clamps at 1, stops playing,
			// still evaluates the final time.
			instance.Update(0.6f, library, sink);

			Assert.AreEqual(1f, instance.Time, SinkAssert.TOLERANCE);
			Assert.IsFalse(instance.Playing);
			Assert.AreEqual(2, sink.PositionWrites);

			// A stopped instance no longer updates.
			instance.Update(0.1f, library, sink);

			Assert.AreEqual(1f, instance.Time, SinkAssert.TOLERANCE);
			Assert.AreEqual(2, sink.PositionWrites);
		}

		[Test]
		public void Update_LoopWrap_WrapsTimeIntoDuration()
		{
			AnimationClipData clip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f },
				new[] { new Vector3(1f, 0f, 0f) },
				duration: 1f);

			var timeline = SingleRefTimeline(
				new TimelineClipRef { ClipId = "clip" },
				duration: 1f,
				wrap: ECurveWrap.Loop);

			var library = TimelineTestFixtures.MakeLibrary(("clip", clip));

			var sink = new RecordingSink();

			var instance = new TimelineInstance(timeline);

			instance.Update(1.25f, library, sink);

			Assert.AreEqual(0.25f, instance.Time, SinkAssert.TOLERANCE);
			Assert.IsTrue(instance.Playing);
			SinkAssert.Vec3(new Vector3(1f, 0f, 0f), sink.GetPosition("bone"));
		}

		private static TimelineData SingleRefTimeline(
			TimelineClipRef clipRef,
			float duration,
			ECurveWrap wrap = ECurveWrap.Clamp)
		{
			return new TimelineData
			{
				Name = "timeline",
				Duration = duration,
				Wrap = wrap,
				Tracks = new[]
				{
					new TimelineTrack { Clips = new[] { clipRef } },
				},
			};
		}
	}
}
