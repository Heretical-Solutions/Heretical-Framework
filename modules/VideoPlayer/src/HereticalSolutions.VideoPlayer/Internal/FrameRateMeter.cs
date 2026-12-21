using System;
using System.Collections.Generic;

namespace HereticalSolutions.VideoPlayer.Internal
{
	/// <summary>
	/// Sliding-window frame-rate meter. Fed with presentation timestamps;
	/// reports frames-per-second over the trailing window.
	/// </summary>
	public sealed class FrameRateMeter
	{
		private readonly TimeSpan window;

		private readonly Queue<DateTime> timestamps = new Queue<DateTime>();

		public FrameRateMeter(
			TimeSpan? window = null)
		{
			this.window = window ?? TimeSpan.FromSeconds(1.0);
		}

		/// <summary>Records a presented frame at the given timestamp.</summary>
		public void Record(DateTime utcNow)
		{
			timestamps.Enqueue(utcNow);

			Trim(utcNow);
		}

		/// <summary>Frames per second over the trailing window.</summary>
		public float MeasuredRate
		{
			get
			{
				if (timestamps.Count < 2)
					return 0f;

				return (float)(timestamps.Count / window.TotalSeconds);
			}
		}

		public void Reset()
		{
			timestamps.Clear();
		}

		private void Trim(DateTime utcNow)
		{
			DateTime cutoff = utcNow - window;

			while (timestamps.Count > 0 && timestamps.Peek() < cutoff)
				timestamps.Dequeue();
		}
	}
}
