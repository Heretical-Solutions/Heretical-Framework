using System;
using System.Threading;
using NUnit.Framework;

namespace HereticalSolutions.ScreenRecording.Tests
{
	[TestFixture]
	public class RecordingClockTests
	{
		[Test]
		public void Start_FromZero_AdvancesMonotonically()
		{
			var clock = new RecordingClock();

			Assert.That(clock.NowTicks, Is.EqualTo(0));

			clock.Start();
			Thread.Sleep(20);

			long t1 = clock.NowTicks;
			Thread.Sleep(10);
			long t2 = clock.NowTicks;

			Assert.That(t1, Is.GreaterThan(0), "Clock should advance after Start.");
			Assert.That(t2, Is.GreaterThan(t1), "Clock must be monotonic.");
		}

		[Test]
		public void Pause_FreezesTime_PausedGapExcluded()
		{
			var clock = new RecordingClock();
			clock.Start();
			Thread.Sleep(20);

			clock.Pause();
			long frozen = clock.NowTicks;

			Thread.Sleep(50); // paused gap — must NOT be counted

			Assert.That(clock.NowTicks, Is.EqualTo(frozen), "Paused clock must be frozen.");
		}

		[Test]
		public void Resume_ContinuesWithoutCountingPausedGap()
		{
			var clock = new RecordingClock();
			clock.Start();
			Thread.Sleep(20);
			clock.Pause();
			long frozen = clock.NowTicks;

			Thread.Sleep(60); // paused gap — must NOT be counted

			clock.Resume();
			Thread.Sleep(20);

			long after = clock.NowTicks;

			// The paused gap (~60ms) must NOT be counted: elapsed grows by only the
			// ~20ms post-resume segment, not the ~60ms pause. Compare the post-resume
			// delta against the frozen value. Generous bound for scheduling jitter.
			long postResumeDelta = after - frozen;

			Assert.That(after, Is.GreaterThan(frozen), "Clock must advance after resume.");
			Assert.That(postResumeDelta, Is.LessThan(MsToTicks(55)),
				"Paused gap must not be counted (post-resume growth should be ~20ms, not ~80ms).");
		}

		[Test]
		public void Stop_FreezesAtFinalDuration()
		{
			var clock = new RecordingClock();
			clock.Start();
			Thread.Sleep(20);
			clock.Stop();

			long final = clock.NowTicks;
			Thread.Sleep(20);

			Assert.That(clock.NowTicks, Is.EqualTo(final), "Stopped clock must stay frozen.");
			Assert.That(clock.IsRunning, Is.False);
		}

		[Test]
		public void Elapsed_MatchesTimeSpanConversion()
		{
			var clock = new RecordingClock();
			clock.Start();
			Thread.Sleep(30);
			clock.Stop();

			double seconds = clock.Elapsed.TotalSeconds;
			Assert.That(seconds, Is.GreaterThan(0.02), "Elapsed should reflect real running time.");
		}

		private static long MsToTicks(double ms)
		{
			// Default timebase = 10,000,000 ticks/sec.
			return (long)(ms * 10_000);
		}
	}
}
