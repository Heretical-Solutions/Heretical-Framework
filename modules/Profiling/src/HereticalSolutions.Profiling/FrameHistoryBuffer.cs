using System.Collections.Generic;

namespace HereticalSolutions.Profiling
{
	/// <summary>
	/// Fixed-capacity ring buffer implementation of <see cref="IFrameHistory"/>.
	/// Oldest frames are overwritten when capacity is exceeded.
	/// </summary>
	public sealed class FrameHistoryBuffer
		: IFrameHistory
	{
		private readonly FrameSnapshot[] buffer;
		private int head;   // next write position
		private int count;

		/// <summary>
		/// Initializes a new frame history buffer. Capacities of zero or
		/// below are clamped to a single frame.
		/// </summary>
		/// <param name="capacity">
		/// Maximum number of frames to retain; the oldest frames are
		/// overwritten when capacity is exceeded.
		/// </param>
		public FrameHistoryBuffer(
			int capacity)
		{
			if (capacity <= 0)
				capacity = 1;

			buffer = new FrameSnapshot[capacity];
			head = 0;
			count = 0;
		}

		/// <inheritdoc/>
		public int Capacity => buffer.Length;

		/// <inheritdoc/>
		public int Count => count;

		/// <inheritdoc/>
		public IEnumerable<FrameSnapshot> Frames
		{
			get
			{
				for (int i = 0; i < count; i++)
					yield return GetFrame(i);
			}
		}

		/// <summary>
		/// Records a frame snapshot into the ring buffer.
		/// </summary>
		public void RecordFrame(
			FrameSnapshot frame)
		{
			buffer[head] = frame;
			head = (head + 1) % buffer.Length;

			if (count < buffer.Length)
				count++;
		}

		/// <inheritdoc/>
		public FrameSnapshot GetFrame(
			int index)
		{
			if (index < 0 || index >= count)
				throw new System.ArgumentOutOfRangeException(nameof(index));

			// Index 0 = oldest. If buffer is full, oldest is at head position.
			int actualIndex;

			if (count < buffer.Length)
			{
				actualIndex = index;
			}
			else
			{
				actualIndex = (head + index) % buffer.Length;
			}

			return buffer[actualIndex];
		}

		/// <inheritdoc/>
		public void Clear()
		{
			head = 0;
			count = 0;
		}
	}
}
