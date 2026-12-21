using System;

using HereticalSolutions.VideoPlayer;

using NUnit.Framework;

namespace HereticalSolutions.VideoPlayer.Interfaces.Tests
{
	/// <summary>
	/// Behavior contracts for the <see cref="VideoSource"/> carrier: the
	/// local-file factory, the URI sniffing, the network flag, and the
	/// value-equality surface.
	/// </summary>
	[TestFixture]
	public sealed class VideoSourceTests
	{
		[Test]
		public void FromPathCreatesALocalFileSource()
		{
			VideoSource source = VideoSource.FromPath("/media/trailer.mp4");

			Assert.That(source.Uri, Is.EqualTo("/media/trailer.mp4"));
			Assert.That(source.Kind, Is.EqualTo(EVideoSourceKind.LocalFile));
			Assert.That(source.IsNetwork, Is.False);
			Assert.That(source.ToString(), Is.EqualTo("/media/trailer.mp4"));
		}

		[Test]
		public void FromPathRejectsNullAndEmpty()
		{
			Assert.That(
				() => VideoSource.FromPath(null),
				Throws.TypeOf<ArgumentException>()
					.With.Property("ParamName").EqualTo("path"));

			Assert.That(
				() => VideoSource.FromPath(string.Empty),
				Throws.TypeOf<ArgumentException>()
					.With.Property("ParamName").EqualTo("path"));
		}

		[Test]
		public void FromUriSniffsHttpAndHttpsCaseInsensitively()
		{
			Assert.That(
				VideoSource.FromUri("http://stream.example/live").Kind,
				Is.EqualTo(EVideoSourceKind.Http));

			Assert.That(
				VideoSource.FromUri("https://stream.example/live").Kind,
				Is.EqualTo(EVideoSourceKind.Http));

			Assert.That(
				VideoSource.FromUri("HTTPS://STREAM.EXAMPLE/LIVE").Kind,
				Is.EqualTo(EVideoSourceKind.Http));

			Assert.That(
				VideoSource.FromUri("http://stream.example/live").IsNetwork,
				Is.True);
		}

		[Test]
		public void FromUriSniffsRtspAndRtmp()
		{
			Assert.That(
				VideoSource.FromUri("rtsp://camera.example/stream1").Kind,
				Is.EqualTo(EVideoSourceKind.Rtsp));

			Assert.That(
				VideoSource.FromUri("RTMP://push.example/live").Kind,
				Is.EqualTo(EVideoSourceKind.Rtmp));

			Assert.That(
				VideoSource.FromUri("rtsp://camera.example/stream1").IsNetwork,
				Is.True);
		}

		[Test]
		public void FromUriTreatsUnknownSchemesAsLocalFile()
		{
			Assert.That(
				VideoSource.FromUri("ftp://files.example/movie.mp4").Kind,
				Is.EqualTo(EVideoSourceKind.LocalFile));

			Assert.That(
				VideoSource.FromUri("C:\\media\\trailer.mp4").Kind,
				Is.EqualTo(EVideoSourceKind.LocalFile));

			Assert.That(
				VideoSource.FromUri("trailer.mp4").IsNetwork,
				Is.False);
		}

		[Test]
		public void FromUriRejectsNullAndEmpty()
		{
			Assert.That(
				() => VideoSource.FromUri(null),
				Throws.TypeOf<ArgumentException>()
					.With.Property("ParamName").EqualTo("uri"));

			Assert.That(
				() => VideoSource.FromUri(string.Empty),
				Throws.TypeOf<ArgumentException>()
					.With.Property("ParamName").EqualTo("uri"));
		}

		[Test]
		public void EqualityComparesUriAndKind()
		{
			VideoSource first = VideoSource.FromUri("http://stream.example/live");
			VideoSource same = VideoSource.FromUri("http://stream.example/live");
			VideoSource other = VideoSource.FromUri("https://stream.example/live");
			VideoSource local = VideoSource.FromPath("http://stream.example/live");

			Assert.That(first, Is.EqualTo(same));
			Assert.That(first.GetHashCode(), Is.EqualTo(same.GetHashCode()));
			Assert.That(first, Is.Not.EqualTo(other));
			Assert.That(first, Is.Not.EqualTo(local));
			Assert.That(first.Equals((object)same), Is.True);
			Assert.That(first.Equals((object)null), Is.False);
			Assert.That(first.Equals("http://stream.example/live"), Is.False);
		}

		[Test]
		public void IsNetworkIsTrueForEveryNetworkKind()
		{
			foreach (EVideoSourceKind kind in new[]
			{
				EVideoSourceKind.Http,
				EVideoSourceKind.Rtsp,
				EVideoSourceKind.Rtmp,
			})
			{
				VideoSource source = VideoSource.FromUri(SampleUri(kind));

				Assert.That(
					source.Kind,
					Is.EqualTo(kind));

				Assert.That(source.IsNetwork, Is.True);
			}
		}

		private static string SampleUri(EVideoSourceKind kind)
		{
			switch (kind)
			{
				case EVideoSourceKind.Http:
					return "http://stream.example/live";
				case EVideoSourceKind.Rtsp:
					return "rtsp://camera.example/stream1";
				case EVideoSourceKind.Rtmp:
					return "rtmp://push.example/live";
				default:
					throw new ArgumentOutOfRangeException(nameof(kind));
			}
		}
	}
}