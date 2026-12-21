using System;

using HereticalSolutions.VideoPlayer;

using NUnit.Framework;

namespace HereticalSolutions.VideoPlayer.Interfaces.Tests
{
	/// <summary>
	/// Behavior contracts for the seven event-payload types: constructor
	/// round-trips, the optional-exception default, and the sealed
	/// EventArgs derivation the player and backend events rely on.
	/// </summary>
	[TestFixture]
	public sealed class EventArgsTests
	{
		[Test]
		public void StateChangedEventArgsRoundTrip()
		{
			VideoPlayerStateChangedEventArgs args = new VideoPlayerStateChangedEventArgs(
				EVideoPlayerState.Ready,
				EVideoPlayerState.Playing);

			Assert.That(args.PreviousState, Is.EqualTo(EVideoPlayerState.Ready));
			Assert.That(args.NewState, Is.EqualTo(EVideoPlayerState.Playing));
		}

		[Test]
		public void LoadedEventArgsRoundTrip()
		{
			VideoSource source = VideoSource.FromUri("http://stream.example/live");

			VideoLoadedEventArgs args = new VideoLoadedEventArgs(
				source,
				TimeSpan.FromSeconds(125.5),
				1280,
				720);

			Assert.That(args.Source, Is.EqualTo(source));
			Assert.That(args.Duration, Is.EqualTo(TimeSpan.FromSeconds(125.5)));
			Assert.That(args.VideoWidth, Is.EqualTo(1280));
			Assert.That(args.VideoHeight, Is.EqualTo(720));
		}

		[Test]
		public void ErrorEventArgsRoundTripWithAndWithoutException()
		{
			Exception exception = new InvalidOperationException("backend exploded");

			VideoPlayerErrorEventArgs fatal = new VideoPlayerErrorEventArgs(
				"decode failed",
				true,
				exception);

			Assert.That(fatal.Message, Is.EqualTo("decode failed"));
			Assert.That(fatal.IsFatal, Is.True);
			Assert.That(fatal.Exception, Is.SameAs(exception));

			VideoPlayerErrorEventArgs informational = new VideoPlayerErrorEventArgs(
				"reconnect attempt 1",
				false);

			Assert.That(informational.Message, Is.EqualTo("reconnect attempt 1"));
			Assert.That(informational.IsFatal, Is.False);
			Assert.That(informational.Exception, Is.Null);
		}

		[Test]
		public void TrackChangedEventArgsRoundTrip()
		{
			VideoTrackChangedEventArgs args = new VideoTrackChangedEventArgs(640, 360);

			Assert.That(args.Width, Is.EqualTo(640));
			Assert.That(args.Height, Is.EqualTo(360));
		}

		[Test]
		public void FramePresentedEventArgsRoundTrip()
		{
			FramePresentedEventArgs args = new FramePresentedEventArgs(17, true);

			Assert.That(args.FrameNumber, Is.EqualTo(17L));
			Assert.That(args.LoopRestarted, Is.True);

			FramePresentedEventArgs steady = new FramePresentedEventArgs(18, false);

			Assert.That(steady.FrameNumber, Is.EqualTo(18L));
			Assert.That(steady.LoopRestarted, Is.False);
		}

		[Test]
		public void BufferingEventArgsRoundTrip()
		{
			BufferingEventArgs args = new BufferingEventArgs(0.42f);

			Assert.That(args.Progress, Is.EqualTo(0.42f));
		}

		[Test]
		public void BackendErrorEventArgsRoundTrip()
		{
			BackendErrorEventArgs args = new BackendErrorEventArgs("network down", true);

			Assert.That(args.Message, Is.EqualTo("network down"));
			Assert.That(args.IsFatal, Is.True);
		}

		[Test]
		public void PayloadTypesAreSealedEventArgsDerivatives()
		{
			Type[] payloads =
			{
				typeof(BackendErrorEventArgs),
				typeof(BufferingEventArgs),
				typeof(FramePresentedEventArgs),
				typeof(VideoLoadedEventArgs),
				typeof(VideoPlayerErrorEventArgs),
				typeof(VideoPlayerStateChangedEventArgs),
				typeof(VideoTrackChangedEventArgs),
			};

			foreach (Type payload in payloads)
			{
				Assert.That(payload.IsSealed, Is.True, $"'{payload.Name}' must be sealed.");
				Assert.That(
					typeof(EventArgs).IsAssignableFrom(payload),
					Is.True,
					$"'{payload.Name}' must derive from EventArgs.");
			}
		}
	}
}