using System;
using System.Diagnostics;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// The shared recording clock: a single monotonic, <b>pause-aware</b> time
	/// source that stamps every <see cref="IVideoFrame"/> and <see cref="IAudioBuffer"/>.
	///
	/// This is the mechanism that makes duration and A/V sync correct by
	/// construction. Timestamps are <i>measured</i>, not derived from a frame
	/// counter:
	/// <list type="bullet">
	/// <item><description><b>Monotonic</b> — based on <see cref="Stopwatch"/>, so it
	/// never goes backwards and is immune to wall-clock (NTP/DST) jumps.</description></item>
	/// <item><description><b>Pause-aware</b> — pausing suspends the clock, so paused
	/// wall-time simply never produces timestamps. Both the video and audio lanes
	/// share this clock, so they stay in sync across pause/resume with no
	/// segment-merging machinery.</description></item>
	/// <item><description><b>Drift-free</b> — because each frame is stamped with the
	/// actual elapsed time, a late frame is stamped late; the total duration is the
	/// last timestamp, which equals real elapsed (unpaused) time.</description></item>
	/// </list>
	///
	/// Thread-safe. Not static: each recorder owns its own clock instance (the
	/// no-mutable-statics rule), so concurrent recorders are independent.
	/// </summary>
	public sealed class RecordingClock
	{
		private readonly object gate = new object();
		private readonly Stopwatch stopwatch = new Stopwatch();

		/// <summary>
		/// Conversion factor from <see cref="Stopwatch.ElapsedTicks"/> (which are in
		/// <see cref="Stopwatch.Frequency"/> units — NOT 100ns) to this clock's
		/// <see cref="TimeBase"/> ticks. Without this, stopwatch ticks would be
		/// misread as timebase ticks, corrupting every timestamp.
		/// </summary>
		private readonly double stopwatchToTimeBase;

		/// <summary>Elapsed (unpaused) ticks accumulated before the current run segment.</summary>
		private long accumulatedTicks;

		private bool running;

		/// <summary>The time base <see cref="NowTicks"/> is expressed in.</summary>
		public TimeBase TimeBase { get; }

		public RecordingClock()
			: this(TimeBase.Default)
		{
		}

		public RecordingClock(TimeBase timeBase)
		{
			TimeBase = timeBase;
			stopwatchToTimeBase = timeBase.TicksPerSecond / Stopwatch.Frequency;
		}

		/// <summary>Whether the clock is currently advancing (started and not paused).</summary>
		public bool IsRunning
		{
			get { lock (gate) { return running; } }
		}

		/// <summary>
		/// The current presentation timestamp in <see cref="TimeBase"/> ticks:
		/// total elapsed <b>unpaused</b> time since <see cref="Start"/>. When
		/// paused, this value is frozen.
		/// </summary>
		public long NowTicks
		{
			get
			{
				lock (gate)
				{
					long elapsed = accumulatedTicks;

					if (running)
					{
						elapsed += ToTimeBaseTicks(stopwatch.ElapsedTicks);
					}

					return elapsed;
				}
			}
		}

		/// <summary>The current elapsed (unpaused) time as a <see cref="TimeSpan"/>.</summary>
		public TimeSpan Elapsed
		{
			get { return TimeBase.ToTimeSpan(NowTicks); }
		}

		/// <summary>
		/// Starts (or restarts) the clock from zero. Clears any accumulated pause.
		/// </summary>
		public void Start()
		{
			lock (gate)
			{
				accumulatedTicks = 0;
				stopwatch.Restart();
				running = true;
			}
		}

		/// <summary>
		/// Suspends the clock. <see cref="NowTicks"/> freezes; time spent paused is
		/// excluded from all future timestamps. No-op if already paused.
		/// </summary>
		public void Pause()
		{
			lock (gate)
			{
				if (!running)
				{
					return;
				}

				accumulatedTicks += ToTimeBaseTicks(stopwatch.ElapsedTicks);
				stopwatch.Reset();
				running = false;
			}
		}

		/// <summary>
		/// Resumes a paused clock without counting the paused gap. No-op if running.
		/// </summary>
		public void Resume()
		{
			lock (gate)
			{
				if (running)
				{
					return;
				}

				stopwatch.Restart();
				running = true;
			}
		}

		/// <summary>
		/// Stops the clock and freezes <see cref="NowTicks"/> at its current value
		/// (the final recorded duration). No-op if already stopped/paused.
		/// </summary>
		public void Stop()
		{
			lock (gate)
			{
				if (running)
				{
					accumulatedTicks += ToTimeBaseTicks(stopwatch.ElapsedTicks);
				}

				stopwatch.Reset();
				running = false;
			}
		}

		/// <summary>Converts <see cref="Stopwatch.ElapsedTicks"/> to <see cref="TimeBase"/> ticks.</summary>
		private long ToTimeBaseTicks(long stopwatchTicks)
		{
			return (long)(stopwatchTicks * stopwatchToTimeBase);
		}
	}
}
