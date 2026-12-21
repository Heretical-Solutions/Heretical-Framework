using System;
using System.Collections.Generic;
using System.Linq;
using HereticalSolutions.Audio.ControlBoard.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.ControlBoard.Tests
{
	[TestFixture]
	public class MusicTrackTests
	{
		private TestBoard harness;
		private ControlBoard board;

		[SetUp]
		public void SetUp()
		{
			harness = TestBoard.Create();
			board = harness.Board;
		}

		[TearDown]
		public void TearDown()
		{
			harness.Dispose();
		}

		private static MusicSegment MakeSegment(string name, bool loops, float lengthBars = 4f)
		{
			return new MusicSegment(name, new FakeSource[] { new FakeSource() }, lengthBars, loops);
		}

		[Test]
		public void Constructor_InvalidArguments_Throw()
		{
			Assert.Throws<ArgumentException>(() => new MusicTrack(board, "t", 0f, 4, new[] { MakeSegment("a", true) }));
			Assert.Throws<ArgumentException>(() => new MusicTrack(board, "t", 120f, 0, new[] { MakeSegment("a", true) }));
			Assert.Throws<ArgumentNullException>(() => new MusicTrack(board, "t", 120f, 4, null));
			Assert.Throws<ArgumentException>(() => new MusicTrack(board, "t", 120f, 4, Array.Empty<IMusicSegment>()));
		}

		[Test]
		public void Segment_Constructor_InvalidArguments_Throw()
		{
			Assert.Throws<ArgumentNullException>(() => new MusicSegment("a", null, 4f, true));
			Assert.Throws<ArgumentException>(() => new MusicSegment("a", new FakeSource[] { new FakeSource() }, 0f, true));
		}

		[Test]
		public void Durations_DeriveFromBpmAndBarLength()
		{
			var track = board.CreateMusicTrack("theme", 120f, 4, new[] { MakeSegment("a", true) });
			Assert.AreEqual(0.5f, track.BeatDuration, 1e-4f);
			Assert.AreEqual(2f, track.BarDuration, 1e-4f);
			Assert.AreEqual(120f, track.BPM, 1e-4f);
			Assert.AreEqual(4, track.BeatsPerBar);
			Assert.AreEqual(1, track.Segments.Count);
		}

		[Test]
		public void Play_StartsFirstSegmentAsLooping()
		{
			var layer = new FakeSource();
			var segment = new MusicSegment("intro", new[] { layer }, 4f, loops: true);
			var track = board.CreateMusicTrack("theme", 120f, 4, new[] { segment });

			track.Play();

			Assert.AreSame(segment, track.Current);
			Assert.AreEqual(PlaybackMode.Loop, layer.DefaultPlaybackMode);
			Assert.AreEqual(1, layer.CreatedVoices.Count);
			Assert.AreEqual(1f, layer.CreatedVoices[0].Volume, 1e-4f);
		}

		[Test]
		public void Play_UnknownSegmentName_Throws()
		{
			var track = board.CreateMusicTrack("theme", 120f, 4, new[] { MakeSegment("a", true) });
			Assert.Throws<ArgumentException>(() => track.Play("missing"));
		}

		[Test]
		public void Play_NamedSegment_StartsAsOneShot()
		{
			var layer = new FakeSource();
			var intro = MakeSegment("intro", true);
			var outro = new MusicSegment("outro", new[] { layer }, 2f, loops: false);
			var track = board.CreateMusicTrack("theme", 120f, 4, new[] { intro, outro });

			track.Play("outro");

			Assert.AreEqual("outro", track.Current.Name);
			Assert.AreEqual(PlaybackMode.OneShot, layer.DefaultPlaybackMode);
		}

		[Test]
		public void Stop_StopsVoicesAndClearsCurrent()
		{
			var layer = new FakeSource();
			var segment = new MusicSegment("a", new[] { layer }, 4f, loops: true);
			var track = board.CreateMusicTrack("theme", 120f, 4, new[] { segment });
			track.Play();
			var voice = layer.CreatedVoices[0];

			track.Stop();

			Assert.IsNull(track.Current);
			Assert.IsTrue(voice.IsStopped);
		}

		[Test]
		public void BoardUpdate_RaisesBeatAndBarEvents()
		{
			var track = board.CreateMusicTrack("theme", 120f, 4, new[] { MakeSegment("a", true) });
			var beats = new List<int>();
			var bars = new List<int>();
			track.BeatTick += (sender, beat) => beats.Add(beat);
			track.BarTick += (sender, bar) => bars.Add(bar);

			track.Play();
			board.Update(0.5f);
			CollectionAssert.AreEqual(new[] { 1 }, beats);
			Assert.AreEqual(0, bars.Count);

			board.Update(1.5f);
			CollectionAssert.AreEqual(new[] { 2, 3, 4 }, beats.Skip(1));
			CollectionAssert.AreEqual(new[] { 1 }, bars);
		}

		[Test]
		public void CurrentBar_TracksFractionalProgress()
		{
			var track = board.CreateMusicTrack("theme", 120f, 4, new[] { MakeSegment("a", true) });
			track.Play();
			Assert.AreEqual(0f, track.CurrentBar, 1e-4f);
			board.Update(1f);
			Assert.AreEqual(0.5f, track.CurrentBar, 1e-4f);
		}

		[Test]
		public void TransitionToSegment_SwitchesAtBarBoundary()
		{
			var loopLayer = new FakeSource();
			var loopSegment = new MusicSegment("loop", new[] { loopLayer }, 4f, loops: true);
			var endLayer = new FakeSource();
			var endSegment = new MusicSegment("end", new[] { endLayer }, 2f, loops: false);
			var track = board.CreateMusicTrack("theme", 120f, 4, new[] { loopSegment, endSegment });

			track.Play("loop");
			track.TransitionToSegment("end");

			board.Update(track.BarDuration);

			Assert.AreSame(endSegment, track.Current);
			Assert.AreEqual(1, endLayer.CreatedVoices.Count);
			Assert.AreEqual(PlaybackMode.OneShot, endLayer.DefaultPlaybackMode);
		}

		[Test]
		public void TransitionToSegment_UnknownName_Throws()
		{
			var track = board.CreateMusicTrack("theme", 120f, 4, new[] { MakeSegment("a", true) });
			track.Play();
			Assert.Throws<ArgumentException>(() => track.TransitionToSegment("missing"));
		}

		[Test]
		public void NonLoopingSegmentEnd_AutoStopsWithoutPending()
		{
			var layer = new FakeSource();
			var segment = new MusicSegment("a", new[] { layer }, 1f, loops: false);
			var track = board.CreateMusicTrack("theme", 120f, 4, new[] { segment });
			track.Play();

			board.Update(track.BarDuration);

			Assert.IsNull(track.Current);
			Assert.IsTrue(layer.CreatedVoices[0].IsStopped);
		}

		[Test]
		public void NonLoopingSegmentEnd_WithPending_Transitions()
		{
			var first = MakeSegment("first", loops: false, lengthBars: 1f);
			var second = MakeSegment("second", loops: true);
			var track = board.CreateMusicTrack("theme", 120f, 4, new[] { first, second });
			track.Play("first");

			track.TransitionToSegment("second");
			board.Update(track.BarDuration);

			Assert.AreSame(second, track.Current);
		}

		[Test]
		public void Board_CreateMusicTrack_DuplicateName_Throws()
		{
			board.CreateMusicTrack("theme", 120f, 4, new[] { MakeSegment("a", true) });
			Assert.Throws<ArgumentException>(
				() => board.CreateMusicTrack("theme", 120f, 4, new[] { MakeSegment("a", true) }));
			Assert.IsNotNull(board.GetMusicTrack("theme"));
			Assert.IsNull(board.GetMusicTrack("missing"));
			Assert.AreEqual(1, board.MusicTracks.Count);
		}

		[Test]
		public void Board_CreateMusicSegment_ValidatesLayers()
		{
			Assert.Throws<ArgumentNullException>(
				() => board.CreateMusicSegment("seg", null, 4f, true));
			var segment = board.CreateMusicSegment("seg", new FakeSource[] { new FakeSource() }, 4f, false);
			Assert.AreEqual("seg", segment.Name);
			Assert.AreEqual(4f, segment.LengthBars, 1e-6f);
			Assert.IsFalse(segment.Loops);
			Assert.AreEqual(1, segment.Layers.Count);
		}
	}
}