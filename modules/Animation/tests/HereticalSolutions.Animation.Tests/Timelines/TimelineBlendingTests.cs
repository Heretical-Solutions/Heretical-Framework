using System.Numerics;

using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Timelines;

using NUnit.Framework;

namespace HereticalSolutions.Animation.Tests.Timelines
{
	[TestFixture]
	public class TimelineBlendingTests
	{
		[Test]
		public void Update_OverlappingRefsOnBaseTrack_CrossfadeByWeight()
		{
			// A: constant x=2 over [0, 1]; B: constant x=10 over [0, 1].
			// Both refs span [0, 1) at Weight 0.5. At the overlap center
			// (0.5): A establishes 2 at full strength (the accumulator has
			// no value yet), B merges with weight 0.5:
			// 2 + (10 − 2) × 0.5 = 6 — the midpoint.
			AnimationClipData clipA = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f },
				new[] { new Vector3(2f, 0f, 0f) },
				duration: 1f);

			AnimationClipData clipB = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f },
				new[] { new Vector3(10f, 0f, 0f) },
				duration: 1f);

			var timeline = new TimelineData
			{
				Name = "crossfade",
				Duration = 2f,
				Tracks = new[]
				{
					new TimelineTrack
					{
						Clips = new[]
						{
							new TimelineClipRef { ClipId = "a", Weight = 0.5f },
							new TimelineClipRef { ClipId = "b", Weight = 0.5f },
						},
					},
				},
			};

			var library = TimelineTestFixtures.MakeLibrary(
				("a", clipA),
				("b", clipB));

			var sink = new RecordingSink();

			var instance = new TimelineInstance(timeline);

			instance.Update(0.5f, library, sink);

			SinkAssert.Vec3(new Vector3(6f, 0f, 0f), sink.GetPosition("bone"));
		}

		[Test]
		public void Update_EaseRamps_ZeroAtEdgesFullAtCenter()
		{
			// Second ref (constant x=10) over [0, 1) with EaseIn = 0.4 and
			// EaseOut = 0.4; the first ref is a constant x=2 base.
			// Ease factor: 0 at the edges, 1 at the center.
			AnimationClipData baseClip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f },
				new[] { new Vector3(2f, 0f, 0f) },
				duration: 1f);

			AnimationClipData easedClip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f },
				new[] { new Vector3(10f, 0f, 0f) },
				duration: 1f);

			var timeline = new TimelineData
			{
				Name = "ease",
				Duration = 2f,
				Tracks = new[]
				{
					new TimelineTrack
					{
						Clips = new[]
						{
							new TimelineClipRef { ClipId = "base" },
							new TimelineClipRef
							{
								ClipId = "eased",
								EaseIn = 0.4f,
								EaseOut = 0.4f,
							},
						},
					},
				},
			};

			var library = TimelineTestFixtures.MakeLibrary(
				("base", baseClip),
				("eased", easedClip));

			var instance = new TimelineInstance(timeline);

			// Interval edge: ease = 0 → the eased ref contributes nothing.
			var sink = new RecordingSink();

			instance.Update(0f, library, sink);

			SinkAssert.Vec3(new Vector3(2f, 0f, 0f), sink.GetPosition("bone"));

			// One quarter in: ease = 0.25/0.4 = 0.625
			// → 2 + (10 − 2) × 0.625 = 7.
			sink = new RecordingSink();

			instance.Update(0.25f, library, sink);

			SinkAssert.Vec3(new Vector3(7f, 0f, 0f), sink.GetPosition("bone"));

			// Center: ease = 1 → full weight → x = 10.
			sink = new RecordingSink();

			instance.Update(0.25f, library, sink);

			SinkAssert.Vec3(new Vector3(10f, 0f, 0f), sink.GetPosition("bone"));

			// Symmetric ease-out: ease = (1 − 0.75)/0.4 = 0.625 → x = 7.
			sink = new RecordingSink();

			instance.Update(0.25f, library, sink);

			SinkAssert.Vec3(new Vector3(7f, 0f, 0f), sink.GetPosition("bone"));
		}

		[Test]
		public void Update_AdditiveTrack_ComposesOverBaseTrack()
		{
			// Base track: constant x=1. Second track: additive ref whose
			// clip bakes deltas against its value at reference time 0
			// (x=2 → x=4 over [0, 1], so the delta at t=1 is +2).
			// Weight 0.5 → 1 + 2 × 0.5 = 2. Same hand computation as the
			// ClipBlender additive fixture.
			AnimationClipData baseClip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f },
				new[] { new Vector3(1f, 0f, 0f) },
				duration: 2f);

			AnimationClipData raw = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f, 1f },
				new[] { new Vector3(2f, 0f, 0f), new Vector3(4f, 0f, 0f) });

			AnimationClipData additiveClip = ClipOps.MakeAdditive(raw, 0f);

			var timeline = new TimelineData
			{
				Name = "additive",
				Duration = 2f,
				Tracks = new[]
				{
					new TimelineTrack
					{
						Clips = new[]
						{
							new TimelineClipRef { ClipId = "base" },
						},
					},
					new TimelineTrack
					{
						Clips = new[]
						{
							new TimelineClipRef
							{
								ClipId = "add",
								Weight = 0.5f,
								Additive = true,
							},
						},
					},
				},
			};

			var library = TimelineTestFixtures.MakeLibrary(
				("base", baseClip),
				("add", additiveClip));

			var sink = new RecordingSink();

			var instance = new TimelineInstance(timeline);

			// Timeline 0.75 → clip-local 0.75 → delta +1.5; weight 0.5
			// → 1 + 1.5 × 0.5 = 1.75. (The additive ref's interval is
			// [0, 1): at timeline 1 it has already ended.)
			instance.Update(0.75f, library, sink);

			SinkAssert.Vec3(new Vector3(1.75f, 0f, 0f), sink.GetPosition("bone"));
		}

		[Test]
		public void Update_SecondTrackOverride_AppliesOverBaseTrack()
		{
			AnimationClipData baseClip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f },
				new[] { new Vector3(1f, 0f, 0f) },
				duration: 2f);

			AnimationClipData layerClip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f },
				new[] { new Vector3(10f, 0f, 0f) },
				duration: 2f);

			var timeline = new TimelineData
			{
				Name = "override",
				Duration = 2f,
				Tracks = new[]
				{
					new TimelineTrack
					{
						Clips = new[]
						{
							new TimelineClipRef { ClipId = "base" },
						},
					},
					new TimelineTrack
					{
						Clips = new[]
						{
							new TimelineClipRef { ClipId = "layer", Weight = 0.5f },
						},
					},
				},
			};

			var library = TimelineTestFixtures.MakeLibrary(
				("base", baseClip),
				("layer", layerClip));

			var sink = new RecordingSink();

			var instance = new TimelineInstance(timeline);

			instance.Update(0.5f, library, sink);

			// 1 + (10 − 1) × 0.5 = 5.5.
			SinkAssert.Vec3(new Vector3(5.5f, 0f, 0f), sink.GetPosition("bone"));
		}

		[Test]
		public void Update_MutedTrack_ContributesNothing()
		{
			AnimationClipData baseClip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f },
				new[] { new Vector3(1f, 0f, 0f) },
				duration: 1f);

			AnimationClipData mutedClip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f },
				new[] { new Vector3(100f, 0f, 0f) },
				duration: 1f);

			var timeline = new TimelineData
			{
				Name = "muted",
				Duration = 1f,
				Tracks = new[]
				{
					new TimelineTrack
					{
						Clips = new[]
						{
							new TimelineClipRef { ClipId = "base" },
						},
					},
					new TimelineTrack
					{
						Clips = new[]
						{
							new TimelineClipRef { ClipId = "muted" },
						},
						Muted = true,
					},
				},
			};

			var library = TimelineTestFixtures.MakeLibrary(
				("base", baseClip),
				("muted", mutedClip));

			var sink = new RecordingSink();

			var instance = new TimelineInstance(timeline);

			instance.Update(0.5f, library, sink);

			SinkAssert.Vec3(new Vector3(1f, 0f, 0f), sink.GetPosition("bone"));
			Assert.AreEqual(1, sink.PositionWrites);
		}

		[Test]
		public void Update_MissingClipId_SkipsRefWithoutThrowing()
		{
			AnimationClipData clip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f },
				new[] { new Vector3(1f, 0f, 0f) },
				duration: 1f);

			var timeline = new TimelineData
			{
				Name = "missing",
				Duration = 1f,
				Tracks = new[]
				{
					new TimelineTrack
					{
						Clips = new[]
						{
							new TimelineClipRef { ClipId = "missing" },
							new TimelineClipRef { ClipId = "present" },
						},
					},
				},
			};

			var library = TimelineTestFixtures.MakeLibrary(("present", clip));

			var sink = new RecordingSink();

			var instance = new TimelineInstance(timeline);

			Assert.DoesNotThrow(() => instance.Update(0.5f, library, sink));

			SinkAssert.Vec3(new Vector3(1f, 0f, 0f), sink.GetPosition("bone"));
			Assert.AreEqual(1, sink.PositionWrites);
		}

		[Test]
		public void Update_EmbeddedClip_TakesPrecedenceOverClipId()
		{
			AnimationClipData embedded = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f },
				new[] { new Vector3(5f, 0f, 0f) },
				duration: 1f);

			AnimationClipData libraryClip = ClipTestFixtures.MakePositionClip(
				"bone",
				new[] { 0f },
				new[] { new Vector3(9f, 0f, 0f) },
				duration: 1f);

			var timeline = new TimelineData
			{
				Name = "embedded",
				Duration = 1f,
				Tracks = new[]
				{
					new TimelineTrack
					{
						Clips = new[]
						{
							new TimelineClipRef
							{
								ClipId = "library",
								Embedded = embedded,
							},
						},
					},
				},
			};

			var library = TimelineTestFixtures.MakeLibrary(("library", libraryClip));

			var sink = new RecordingSink();

			var instance = new TimelineInstance(timeline);

			instance.Update(0.5f, library, sink);

			SinkAssert.Vec3(new Vector3(5f, 0f, 0f), sink.GetPosition("bone"));
		}
	}
}
