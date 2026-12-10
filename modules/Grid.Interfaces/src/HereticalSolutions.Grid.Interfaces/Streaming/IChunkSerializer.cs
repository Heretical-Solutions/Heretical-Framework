namespace HereticalSolutions.Grid
{
	/// <summary>
	/// Chunk persistence hook. Core stays persistence-agnostic; a PersistenceV3 adapter
	/// implements this separately.
	/// </summary>
	public interface IChunkSerializer<TCell> where TCell : struct
	{
		/// <summary>Loads a chunk's cells into the buffer. False = no data (fresh chunk).</summary>
		bool TryLoad(ChunkCoordinates coords, TCell[] destination);

		void Save(ChunkCoordinates coords, System.ReadOnlySpan<TCell> source);
	}
}
