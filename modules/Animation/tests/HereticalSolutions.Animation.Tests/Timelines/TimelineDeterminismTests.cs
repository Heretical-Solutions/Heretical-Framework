using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Timelines;

using NUnit.Framework;

namespace HereticalSolutions.Animation.Tests.Timelines
{
	[TestFixture]
	public class TimelineDeterminismTests
	{
		[Test]
		public void Update_SameSequenceTwice_IdenticalSinkStateAndEvents()
		{
			AnimationClipData clipA = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f, 1f },
				new[] { Vector3.Zero, new Vector3(4f, 0f, 0f) });

			clipA.Events = new[] { new ClipEvent(0.4f, "clip-a") };

			AnimationClipData clipB = ClipTestFixtures.MakeRotationClip(
				"bone",
				new[] { 0f, 1f },
				new[] { (Vector3.UnitY, 0f), (Vector3.UnitY, 90f) });

			var timeline = new TimelineData
			{
				Name = "determinism",
				Duration = 2f,
				Tracks = new[]
				{
					new TimelineTrack
					{
						Clips = new[]
						{
							new TimelineClipRef { ClipId = "a" },
							new TimelineClipRef { ClipId = "b", Weight = 0.5f },
						},
					},
				},
				Markers = new[]
				{
					new MarkerTrack
					{
						Markers = new[] { new ClipEvent(0.75f, "marker") },
					},
				},
			};

			var library = TimelineTestFixtures.MakeLibrary(
				("a", clipA),
				("b", clipB));

			float[] steps = { 0.25f, 0.25f, 0.5f, 0.3f };

			RunSequence(timeline, library, steps,
				out RecordingSink sinkA, out IReadOnlyList<ClipEvent> eventsA);

			RunSequence(timeline, library, steps,
				out RecordingSink sinkB, out IReadOnlyList<ClipEvent> eventsB);

			SinkAssert.Vec3(sinkA.GetPosition("bone"), sinkB.GetPosition("bone"));
			SinkAssert.Quat(sinkA.GetRotation("bone"), sinkB.GetRotation("bone"));
			Assert.AreEqual(sinkA.PositionWrites, sinkB.PositionWrites);
			Assert.AreEqual(sinkA.RotationWrites, sinkB.RotationWrites);

			Assert.AreEqual(eventsA.Count, eventsB.Count);

			for (int i = 0; i < eventsA.Count; i++)
			{
				Assert.AreEqual(eventsA[i].Id, eventsB[i].Id);
				Assert.AreEqual(
					eventsA[i].Time, eventsB[i].Time, SinkAssert.TOLERANCE);
			}
		}

		private static void RunSequence(
			TimelineData timeline,
			IAnimationClipLibrary library,
			float[] steps,
			out RecordingSink sink,
			out IReadOnlyList<ClipEvent> events)
		{
			sink = new RecordingSink();

			var collected = new List<ClipEvent>();

			var instance = new TimelineInstance(timeline);

			for (int i = 0; i < steps.Length; i++)
			{
				instance.Update(steps[i], library, sink);

				collected.AddRange(instance.DrainEvents());
			}

			events = collected;
		}
	}
}
