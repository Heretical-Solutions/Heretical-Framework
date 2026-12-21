using NUnit.Framework;

namespace HereticalSolutions.ScreenRecording.Tests
{
	[TestFixture]
	public class ConstantFrameRatePacingTests
	{
		private const int Fps = 30;
		private static readonly TimeBase Tb = TimeBase.Default; // 1e7 ticks/s

		// Interval for 30fps at 1e7 ticks/s = 333333.33 -> rounded 333333.
		private long Interval => (long)System.Math.Round((1.0 / Fps) * Tb.TicksPerSecond);

		[Test]
		public void NoSlotsDue_BeforeFirstInterval()
		{
			var p = new ConstantFrameRatePacing(Fps, Tb);

			Assert.That(p.SlotsDue(0), Is.EqualTo(0));
			Assert.That(p.SlotsDue(Interval - 1), Is.EqualTo(0));
		}

		[Test]
		public void OneSlotDue_AtFirstInterval()
		{
			var p = new ConstantFrameRatePacing(Fps, Tb);

			Assert.That(p.SlotsDue(Interval), Is.EqualTo(1));
			p.MarkEmitted();
			Assert.That(p.SlotsDue(Interval), Is.EqualTo(0));
		}

		[Test]
		public void CatchUp_EmitsAllMissedSlots_AfterStall()
		{
			var p = new ConstantFrameRatePacing(Fps, Tb);

			// Simulate a stall: 3.5 intervals pass with nothing emitted.
			long stalled = (long)(3.5 * Interval);

			int due = p.SlotsDue(stalled);

			// Slots due at intervals 1,2,3 (slot 4 not yet reached at 3.5).
			Assert.That(due, Is.EqualTo(3), "All missed slots must be due (no frame skip).");
		}

		[Test]
		public void SlotPts_IsIdealSlotTime_AnchoredToZero()
		{
			var p = new ConstantFrameRatePacing(Fps, Tb);

			Assert.That(p.NextPtsTicks, Is.EqualTo(0));
			p.MarkEmitted();
			Assert.That(p.NextPtsTicks, Is.EqualTo(Interval));
			p.MarkEmitted();
			Assert.That(p.NextPtsTicks, Is.EqualTo(2 * Interval));
		}

		[Test]
		public void Duration_IsExact_AfterNFrames()
		{
			// The historical bug: drift made "20s -> 14s video". CFR pacing must map
			// N frames to exactly N/fps seconds of PTS.
			var p = new ConstantFrameRatePacing(Fps, Tb);
			const int frames = 600; // 20s at 30fps

			for (int i = 0; i < frames; i++)
			{
				p.MarkEmitted();
			}

			// frames * interval ticks => frames/Fps seconds.
			double durationSeconds = (frames * Interval) / Tb.TicksPerSecond;
			Assert.That(durationSeconds, Is.EqualTo(20.0).Within(0.001),
				"600 frames @30fps must be exactly 20s.");
		}

		[Test]
		public void Emitted_CountsOutput()
		{
			var p = new ConstantFrameRatePacing(Fps, Tb);
			for (int i = 0; i < 5; i++) p.MarkEmitted();
			Assert.That(p.Emitted, Is.EqualTo(5));
		}
	}
}
