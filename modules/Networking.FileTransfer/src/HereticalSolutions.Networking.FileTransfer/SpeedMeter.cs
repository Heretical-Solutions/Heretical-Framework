using System;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Sliding-window transfer rate meter (spec §4.6). The runner ticks it every
	/// 250 ms with the current total-bytes counter; the rate is the sum of the
	/// per-tick deltas in the window divided by the window duration. This fixes
	/// the legacy lifetime-average artifacts (speed understated after a pause;
	/// speed frozen between chunk completions).
	///
	/// Not thread-safe — called from the runner only. <see cref="Reset"/>
	/// discards the window (used on resume so the rate is not diluted by the
	/// paused interval and recovers within one window).
	/// </summary>
	public sealed class SpeedMeter
	{
		/// <summary>Default sliding window: 5 s (spec §4.6).</summary>
		public static readonly TimeSpan DefaultWindow = TimeSpan.FromSeconds(5);

		private readonly int slotCount;

		private readonly TimeSpan window;

		private readonly long[] deltas;

		private int head;

		private int count;

		private long windowSum;

		private long lastTotalBytes = -1;

		/// <summary>Creates a meter with a 5 s window.</summary>
		public SpeedMeter()
			: this(DefaultWindow, 20)
		{
		}

		/// <summary>
		/// Creates a meter. <paramref name="slotCount"/> should cover
		/// window / tick interval (250 ms × 20 = 5 s by default).
		/// </summary>
		public SpeedMeter(TimeSpan window, int slotCount)
		{
			if (slotCount < 1)
				throw new ArgumentOutOfRangeException(nameof(slotCount));

			if (window <= TimeSpan.Zero)
				throw new ArgumentOutOfRangeException(nameof(window));

			this.window = window;

			this.slotCount = slotCount;

			deltas = new long[slotCount];
		}

		/// <summary>Current windowed rate in bytes per second.</summary>
		public long BytesPerSecond { get; private set; }

		/// <summary>
		/// Records a tick with the current total-bytes counter and recomputes
		/// the windowed rate.
		/// </summary>
		public void Tick(long totalBytes)
		{
			// The first tick after construction/reset counts its total as bytes
			// received within the first slot (the counter baseline is 0); a
			// negative delta means the counter itself reset (mid-download stream
			// switch) and contributes nothing.
			long delta = lastTotalBytes < 0
				? totalBytes
				: totalBytes - lastTotalBytes;

			if (delta < 0)
				delta = 0;

			lastTotalBytes = totalBytes;

			if (count < slotCount)
			{
				deltas[(head + count) % slotCount] = delta;

				count++;

				windowSum += delta;
			}
			else
			{
				windowSum -= deltas[head];

				deltas[head] = delta;

				windowSum += delta;

				head = (head + 1) % slotCount;
			}

			// Duration covered by the recorded slots.
			double slotDurationSeconds = window.TotalSeconds / slotCount;

			double coveredSeconds = count * slotDurationSeconds;

			if (coveredSeconds <= 0d)
			{
				BytesPerSecond = 0;

				return;
			}

			BytesPerSecond = (long)(windowSum / coveredSeconds);
		}

		/// <summary>
		/// Discards the window. The runner calls this on resume so the paused
		/// interval never enters the rate (spec S7: "speed does not decay toward
		/// 0 during pauses; paused time is not included").
		/// </summary>
		public void Reset()
		{
			Array.Clear(deltas, 0, deltas.Length);

			head = 0;

			count = 0;

			windowSum = 0;

			lastTotalBytes = -1;

			BytesPerSecond = 0;
		}
	}
}
