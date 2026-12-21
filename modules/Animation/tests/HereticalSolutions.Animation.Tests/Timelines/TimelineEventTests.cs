using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;
using HereticalSolutions.Animation.Timelines;

using NUnit.Framework;

namespace HereticalSolutions.Animation.Tests.Timelines
{
	[TestFixture]
	public class TimelineEventTests
	{
		[Test]
		public void DrainEvents_CrossedMarkers_AreRaisedOnce()
		{
			var timeline = MarkerOnlyTimeline(
				duration: 1f,
				markers: new[] { new ClipEvent(0.25f, "early"), new ClipEvent(0.75f, "late") });

			var library = TimelineTestFixtures.MakeLibrary();

			var sink = new RecordingSink();

			var instance = new TimelineInstance(timeline);

			// 0 → 0.5: "early" crossed, "late" not.
			instance.Update(0.5f, library, sink);

			IReadOnlyList<ClipEvent> drained = instance.DrainEvents();

			Assert.AreEqual(1, drained.Count);
			Assert.AreEqual("early", drained[0].Id);

			// 0.5 → 0.9: "late" crossed exactly once.
			instance.Update(0.4f, library, sink);

			drained = instance.DrainEvents();

			Assert.AreEqual(1, drained.Count);
			Assert.AreEqual("late", drained[0].Id);
		}

		[Test]
		public void DrainEvents_NoCrossing_IsEmpty()
		{
			var timeline = MarkerOnlyTimeline(
				duration: 1f,
				markers: new[] { new ClipEvent(0.5f, "mid") });

			var library = TimelineTestFixtures.MakeLibrary();

			var sink = new RecordingSink();

			var instance = new TimelineInstance(timeline);

			instance.Update(0.25f, library, sink);

			Assert.AreEqual(0, instance.DrainEvents().Count);
		}

		[Test]
		public void DrainEvents_DrainClearsPendingEvents()
		{
			var timeline = MarkerOnlyTimeline(
				duration: 1f,
				markers: new[] { new ClipEvent(0.25f, "early") });

			var library = TimelineTestFixtures.MakeLibrary();

			var sink = new RecordingSink();

			var instance = new TimelineInstance(timeline);

			instance.Update(0.5f, library, sink);

			Assert.AreEqual(1, instance.DrainEvents().Count);

			// A second drain without an update returns nothing.
			Assert.AreEqual(0, instance.DrainEvents().Count);
		}

		[Test]
		public void DrainEvents_LoopWrap_ReRaisesOncePerLap()
		{
			var timeline = MarkerOnlyTimeline(
				duration: 1f,
				markers: new[] { new ClipEvent(0.25f, "tick") },
				wrap: ECurveWrap.Loop);

			var library = TimelineTestFixtures.MakeLibrary();

			var sink = new RecordingSink();

			var instance = new TimelineInstance(timeline);

			// Lap 1: crossed at 0.25.
			instance.Update(0.5f, library, sink);

			Assert.AreEqual(1, instance.DrainEvents().Count);

			// 0.5 → 1.1 wraps to 0.1: the wrap raised "tick" at 1.25?
			// No — 1.1 < 1.25. Nothing crossed.
			instance.Update(0.6f, library, sink);

			Assert.AreEqual(0, instance.DrainEvents().Count);

			// 0.1 → 0.3 on the second lap: "tick" crossed again, once.
			instance.Update(0.2f, library, sink);

			IReadOnlyList<ClipEvent> drained = instance.DrainEvents();

			Assert.AreEqual(1, drained.Count);
			Assert.AreEqual("tick", drained[0].Id);
		}

		[Test]
		public void DrainEvents_LoopWrap_ReportsMultipleLaps()
		{
			var timeline = MarkerOnlyTimeline(
				duration: 1f,
				markers: new[] { new ClipEvent(0.25f, "tick") },
				wrap: ECurveWrap.Loop);

			var library = TimelineTestFixtures.MakeLibrary();

			var sink = new RecordingSink();

			var instance = new TimelineInstance(timeline);

			// 0.1 → 2.6 crosses 0.25, 1.25 and 2.25 (not 3.25). Markers
			// are the reused payloads: each lap reports the marker's
			// source time again.
			instance.Time = 0.1f;

			instance.Update(2.5f, library, sink);

			IReadOnlyList<ClipEvent> drained = instance.DrainEvents();

			Assert.AreEqual(3, drained.Count);

			Assert.AreEqual("tick", drained[0].Id);
			Assert.AreEqual("tick", drained[1].Id);
			Assert.AreEqual("tick", drained[2].Id);
		}

		[Test]
		public void DrainEvents_ClipEventsInsideActiveRef_AreRaised()
		{
			// Clip with an event at clip-local 0.5, placed at Start 0.25
			// with Speed 1 → crossed at timeline 0.75. The drained event
			// carries the mapped timeline time.
			var clip = ClipTestFixtures.MakeCustomFloatClip(
				"target", "p",
				new[] { 0f },
				new[] { 1f },
				duration: 1f);

			clip.Events = new[] { new ClipEvent(0.5f, "clip-event", 7f, "payload") };

			var timeline = new TimelineData
			{
				Name = "clip events",
				Duration = 2f,
				Tracks = new[]
				{
					new TimelineTrack
					{
						Clips = new[]
						{
							new TimelineClipRef { ClipId = "clip", Start = 0.25f },
						},
					},
				},
			};

			var library = TimelineTestFixtures.MakeLibrary(("clip", clip));

			var sink = new RecordingSink();

			var instance = new TimelineInstance(timeline);

			instance.Update(0.5f, library, sink);

			Assert.AreEqual(0, instance.DrainEvents().Count);

			instance.Update(0.5f, library, sink);

			IReadOnlyList<ClipEvent> drained = instance.DrainEvents();

			Assert.AreEqual(1, drained.Count);
			Assert.AreEqual("clip-event", drained[0].Id);
			Assert.AreEqual(0.75f, drained[0].Time, SinkAssert.TOLERANCE);
			Assert.AreEqual(7f, drained[0].FloatParam, SinkAssert.TOLERANCE);
			Assert.AreEqual("payload", drained[0].StringParam);
		}

		[Test]
		public void DrainEvents_ClipEventPastTimelineEnd_IsNotRaised()
		{
			// Clip duration 4 with an event at clip-local 2, placed at
			// Start 3 → the event's timeline position is 5, beyond the
			// timeline duration 4. Clamping caps the ref's windows at the
			// timeline end, so the event is never crossed.
			var clip = ClipTestFixtures.MakeCustomFloatClip(
				"target", "p",
				new[] { 0f },
				new[] { 1f },
				duration: 4f);

			clip.Events = new[] { new ClipEvent(2f, "past-end") };

			var timeline = new TimelineData
			{
				Name = "clamped windows",
				Duration = 4f,
				Tracks = new[]
				{
					new TimelineTrack
					{
						Clips = new[]
						{
							new TimelineClipRef { ClipId = "clip", Start = 3f },
						},
					},
				},
			};

			var library = TimelineTestFixtures.MakeLibrary(("clip", clip));

			var sink = new RecordingSink();

			var instance = new TimelineInstance(timeline);

			// 0 → 3.9: clip-local window (0, 0.9] — the event at 2 is
			// not reached.
			instance.Update(3.9f, library, sink);

			Assert.AreEqual(0, instance.DrainEvents().Count);

			// 3.9 → 4.6 clamps at 4: window (0.9, 1.0] — still not
			// reached, and the timeline stops.
			instance.Update(0.7f, library, sink);

			Assert.AreEqual(0, instance.DrainEvents().Count);
			Assert.IsFalse(instance.Playing);
		}

		[Test]
		public void DrainEvents_MarkerAndClipEvent_AreSortedByCrossingTime()
		{
			// Marker at 0.6; clip event at clip-local 0.5 with the ref
			// starting at 0 → crossed at 0.5. Both cross in one update;
			// the drain is ordered by crossing time.
			var clip = ClipTestFixtures.MakeCustomFloatClip(
				"target", "p",
				new[] { 0f },
				new[] { 1f },
				duration: 1f);

			clip.Events = new[] { new ClipEvent(0.5f, "clip") };

			var timeline = new TimelineData
			{
				Name = "ordering",
				Duration = 2f,
				Tracks = new[]
				{
					new TimelineTrack
					{
						Clips = new[]
						{
							new TimelineClipRef { ClipId = "clip" },
						},
					},
				},
				Markers = new[]
				{
					new MarkerTrack
					{
						Markers = new[] { new ClipEvent(0.6f, "marker") },
					},
				},
			};

			var library = TimelineTestFixtures.MakeLibrary(("clip", clip));

			var sink = new RecordingSink();

			var instance = new TimelineInstance(timeline);

			instance.Update(1f, library, sink);

			IReadOnlyList<ClipEvent> drained = instance.DrainEvents();

			Assert.AreEqual(2, drained.Count);
			Assert.AreEqual("clip", drained[0].Id);
			Assert.AreEqual("marker", drained[1].Id);
		}

		[Test]
		public void DrainEvents_ClampWrap_NeverRaisesEventsPastDuration()
		{
			var timeline = MarkerOnlyTimeline(
				duration: 1f,
				markers: new[] { new ClipEvent(0.75f, "late") });

			var library = TimelineTestFixtures.MakeLibrary();

			var sink = new RecordingSink();

			var instance = new TimelineInstance(timeline);

			// 0 → 0.5: nothing crossed.
			instance.Update(0.5f, library, sink);

			Assert.AreEqual(0, instance.DrainEvents().Count);

			// 0.5 → 1.4 clamps at 1.0: "late" (0.75) crossed on the way.
			instance.Update(0.9f, library, sink);

			IReadOnlyList<ClipEvent> drained = instance.DrainEvents();

			Assert.AreEqual(1, drained.Count);
			Assert.AreEqual("late", drained[0].Id);

			// The timeline stopped; further updates raise nothing.
			instance.Update(0.5f, library, sink);

			Assert.AreEqual(0, instance.DrainEvents().Count);
		}

		[Test]
		public void DrainEvents_LoopWrap_ClipEventsReRaisePerLap()
		{
			// Looping timeline, ref covering [0, 1); the clip loops
			// (Wrap = Loop) with an event at clip-local 0.5 → crossed at
			// 0.5 on every lap.
			var clip = ClipTestFixtures.MakeCustomFloatClip(
				"target", "p",
				new[] { 0f },
				new[] { 1f },
				duration: 1f);

			clip.Wrap = ECurveWrap.Loop;

			clip.Events = new[] { new ClipEvent(0.5f, "mid") };

			var timeline = new TimelineData
			{
				Name = "loop clip",
				Duration = 1f,
				Wrap = ECurveWrap.Loop,
				Tracks = new[]
				{
					new TimelineTrack
					{
						Clips = new[]
						{
							new TimelineClipRef { ClipId = "clip" },
						},
					},
				},
			};

			var library = TimelineTestFixtures.MakeLibrary(("clip", clip));

			var sink = new RecordingSink();

			var instance = new TimelineInstance(timeline);

			// Lap 1: crossed at 0.5.
			instance.Update(0.6f, library, sink);

			Assert.AreEqual(1, instance.DrainEvents().Count);

			// Wrap around (0.6 → 1.2 → 0.2) and into lap 2 at 0.7:
			// crossed at 1.5, once more.
			instance.Update(1.1f, library, sink);

			IReadOnlyList<ClipEvent> drained = instance.DrainEvents();

			Assert.AreEqual(1, drained.Count);
			Assert.AreEqual("mid", drained[0].Id);
			Assert.AreEqual(1.5f, drained[0].Time, SinkAssert.TOLERANCE);
		}

		private static TimelineData MarkerOnlyTimeline(
			float duration,
			ClipEvent[] markers,
			ECurveWrap wrap = ECurveWrap.Clamp)
		{
			return new TimelineData
			{
				Name = "markers",
				Duration = duration,
				Wrap = wrap,
				Markers = new[]
				{
					new MarkerTrack { Markers = markers },
				},
			};
		}
	}
}
