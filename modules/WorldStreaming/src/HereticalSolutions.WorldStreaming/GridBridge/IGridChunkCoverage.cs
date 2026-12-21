using System.Collections.Generic;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Maps a streaming cell's world bounds to the grid chunks it covers
	/// (GridStreamingBridge seam, spec §7/Q9). Grid stays independent —
	/// implementations live on the WorldStreaming side.
	/// </summary>
	public interface IGridChunkCoverage
	{
		/// <summary>
		/// Appends every grid chunk overlapped by the descriptor's world
		/// bounds to <paramref name="output"/> (not cleared; deduplication
		/// is the consumer's concern — the bridge refcounts by design).
		/// </summary>
		void GetCoveredChunks(
			in StreamingCellDescriptor descriptor,
			ICollection<HereticalSolutions.Grid.ChunkCoordinates> output);
	}
}
