using System.Collections.Generic;

namespace HereticalSolutions.Profiling
{
	/// <summary>
	/// A fixed-capacity ring buffer that stores per-frame profiling snapshots.
	/// Oldest frames are overwritten when capacity is exceeded.
	/// </summary>
	public interface IFrameHistory
	{
		/// <summary>
		/// Maximum number of frames stored.
		/// </summary>
		int Capacity { get; }

		/// <summary>
		/// Number of frames currently stored (0 to <see cref="Capacity"/>).
		/// </summary>
		int Count { get; }

		/// <summary>
		/// Retrieves a frame by index. Index 0 is the oldest stored frame;
		/// index <c>Count - 1</c> is the most recent.
		/// </summary>
		/// <param name="index">Zero-based frame index.</param>
		/// <returns>The frame snapshot at the given index.</returns>
		FrameSnapshot GetFrame(
			int index);

		/// <summary>
		/// Enumerates all stored frames from oldest to newest.
		/// </summary>
		IEnumerable<FrameSnapshot> Frames { get; }

		/// <summary>
		/// Clears all stored frames.
		/// </summary>
		void Clear();
	}
}
