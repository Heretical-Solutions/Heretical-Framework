using System;
using System.Collections.Generic;

namespace HereticalSolutions.Grid
{
	public enum ChunkState : byte
	{
		Unloaded = 0,
		Loading,
		Loaded,
		Active,
	}

	/// <summary>
	/// Chunked cell storage — the streaming unit. Queries outside residency return false,
	/// never fabricate data.
	/// </summary>
	public interface IChunkedGridMap<TCell> : IGridMap<TCell> where TCell : struct
	{
		int ChunkSize { get; }

		ChunkState GetChunkState(ChunkCoordinates coords);

		bool IsChunkResident(ChunkCoordinates coords);

		bool TryMarkChunkDirty(ChunkCoordinates coords);

		bool TryTakeChunkDirty(ChunkCoordinates coords);

		/// <summary>Copies a resident chunk's cells into the destination buffer.</summary>
		bool TryCopyChunk(ChunkCoordinates coords, TCell[] destination);

		/// <summary>Replaces a resident chunk's cells from the source buffer.</summary>
		bool TrySetChunk(ChunkCoordinates coords, ReadOnlySpan<TCell> source);

		void LoadChunk(ChunkCoordinates coords);

		void ActivateChunk(ChunkCoordinates coords);

		/// <summary>Unloads the chunk; returns false if it wasn't resident.</summary>
		bool UnloadChunk(ChunkCoordinates coords);

		IEnumerable<ChunkCoordinates> ResidentChunks { get; }

		event Action<ChunkCoordinates, ChunkState> OnChunkStateChanged;
	}
}
