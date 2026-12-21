using System;

namespace HereticalSolutions.ScreenRecording
{
	/// <summary>
	/// Constant-frame-rate pacing: emit exactly one output frame per 1/FrameRate
	/// slot, anchored to the shared <see cref="RecordingClock"/>. This guarantees
	/// constant-FPS output whose duration equals real (unpaused) elapsed time —
	/// "7 s recording → 7 s video" — <b>without</b> drift, because the slot
	/// schedule is derived from the absolute clock, not from "when the last frame
	/// happened to be emitted".
	///
	/// When capture hasn't produced a fresh frame for a due slot, the caller
	/// duplicates the most recent captured frame (counted as
	/// <see cref="IRecordingStats.DuplicatedFrames"/>), so motion fidelity degrades
	/// under load but duration and A/V sync stay correct. This is the explicit,
	/// observable CFR trade-off.
	///
	/// Pure and deterministic: all state is internal; <see cref="MarkEmitted"/> is the
	/// per-frame mutator. Not thread-safe (driven from the single encode loop).
	/// </summary>
	public sealed class ConstantFrameRatePacing
	{
		private readonly long frameIntervalTicks;

		/// <summary>The ideal PTS (ticks) of the next slot to emit (slotIndex * interval).</summary>
		private long nextSlotPts;

		/// <summary>Total slots emitted so far.</summary>
		private long emitted;

		/// <summary>
		/// The PTS of the most recently emitted frame. Used to guarantee the output PTS
		/// is strictly monotonic (muxers reject non-increasing timestamps), which can
		/// otherwise be violated when a real captured frame arrives with a real clock PTS
		/// later than the ideal slot time the pacer had already advanced past.
		/// </summary>
		private long lastEmittedPts = -1;

		public ConstantFrameRatePacing(int frameRate, TimeBase timeBase)
		{
			if (frameRate <= 0)
			{
				throw new ArgumentOutOfRangeException(nameof(frameRate));
			}

			// Interval in clock ticks = timebase-ticks-per-second / frameRate.
			double intervalSeconds = 1.0 / frameRate;
			frameIntervalTicks = (long)Math.Round(intervalSeconds * timeBase.TicksPerSecond);

			if (frameIntervalTicks <= 0)
			{
				frameIntervalTicks = 1;
			}

			nextSlotPts = 0;
			emitted = 0;
		}

		/// <summary>The output frame interval in clock ticks.</summary>
		public long FrameIntervalTicks
		{
			get { return frameIntervalTicks; }
		}

		/// <summary>Total output frames emitted so far.</summary>
		public long Emitted
		{
			get { return emitted; }
		}

		/// <summary>
		/// How many output slots are due at <paramref name="nowTicks"/> and have not
		/// yet been emitted. Slot <see cref="Emitted"/> is due when
		/// <c>nowTicks &gt;= (Emitted + 1) * interval</c>, so the first frame is due
		/// after the first full interval. Because the schedule is anchored to
		/// absolute clock time, a stalled capture yields multiple due slots — the
		/// caller duplicates the last frame for each, holding duration without drift.
		/// </summary>
		public int SlotsDue(long nowTicks)
		{
			// Slots strictly before nextSlotPts are already emitted.
			if (nowTicks < nextSlotPts + frameIntervalTicks)
			{
				return 0;
			}

			long due = ((nowTicks - nextSlotPts) / frameIntervalTicks);

			return due > int.MaxValue ? int.MaxValue : (int)due;
		}

		/// <summary>
		/// The presentation timestamp (ticks) to stamp on the next emitted frame — the
		/// ideal slot time (emitted * interval), clamped to be strictly greater than the
		/// previously emitted PTS so the output is always monotonic (muxers reject
		/// non-increasing timestamps). Call once per emitted frame, then
		/// <see cref="MarkEmitted"/>.
		/// </summary>
		public long NextPtsTicks
		{
			get
			{
				// Enforce strict monotonicity: never emit a PTS <= the last one. This
				// guards the case where a real captured frame's clock PTS exceeds the
				// ideal slot time, after which a later duplicate slot would otherwise
				// produce a smaller PTS and trip the muxer.
				long pts = nextSlotPts;
				if (lastEmittedPts >= 0 && pts <= lastEmittedPts)
				{
					pts = lastEmittedPts + 1;
				}

				return pts;
			}
		}

		/// <summary>Marks one output frame emitted, advancing the slot schedule.</summary>
		public void MarkEmitted()
		{
			lastEmittedPts = NextPtsTicks;
			emitted++;
			nextSlotPts = emitted * frameIntervalTicks;
		}

		/// <summary>Resets the schedule (new session). Next slot starts at 0.</summary>
		public void Reset()
		{
			nextSlotPts = 0;
			emitted = 0;
			lastEmittedPts = -1;
		}
	}
}
