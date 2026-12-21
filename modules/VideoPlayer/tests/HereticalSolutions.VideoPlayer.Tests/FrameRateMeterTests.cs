using System;

using NUnit.Framework;

using HereticalSolutions.VideoPlayer.Internal;

namespace HereticalSolutions.VideoPlayer.Tests
{
	[TestFixture]
	public sealed class FrameRateMeterTests
	{
		[Test]
		public void MeasuredRate_OverOneSecondWindow_MatchesFrameCount()
		{
			var meter = new FrameRateMeter();

			DateTime start = new DateTime(2026, 9, 11, 12, 0, 0, DateTimeKind.Utc);

			// 30 frames spread over the trailing second.
			for (int i = 0; i < 30; i++)
				meter.Record(start + TimeSpan.FromMilliseconds(i * 33));

			Assert.AreEqual(30f, meter.MeasuredRate, 0.5f);
		}

		[Test]
		public void MeasuredRate_WithFewerThanTwoFrames_IsZero()
		{
			var meter = new FrameRateMeter();

			meter.Record(DateTime.UtcNow);

			Assert.AreEqual(0f, meter.MeasuredRate);
		}

		[Test]
		public void MeasuredRate_ExpiresOldFrames()
		{
			var meter = new FrameRateMeter();

			DateTime start = new DateTime(2026, 9, 11, 12, 0, 0, DateTimeKind.Utc);

			// 60 frames in the first second, then nothing for two seconds.
			for (int i = 0; i < 60; i++)
				meter.Record(start + TimeSpan.FromMilliseconds(i * 16));

			meter.Record(start + TimeSpan.FromSeconds(3)); // one frame at +3s

			// Only the +3s frame remains in the trailing window → < 2 → 0.
			Assert.AreEqual(0f, meter.MeasuredRate);
		}

		[Test]
		public void Reset_ClearsTheWindow()
		{
			var meter = new FrameRateMeter();

			for (int i = 0; i < 30; i++)
				meter.Record(DateTime.UtcNow);

			meter.Reset();

			Assert.AreEqual(0f, meter.MeasuredRate);
		}
	}
}
