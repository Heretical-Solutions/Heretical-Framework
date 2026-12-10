namespace HereticalSolutions.Grid
{
	/// <summary>
	/// Anchor-driven streaming policy over a chunked map.
	/// </summary>
	public interface IGridWorldStreamer<TCell> where TCell : struct
	{
		void SetAnchor(System.Numerics.Vector3 worldPosition);

		/// <summary>Explicit chunk-coordinate anchor (placement-agnostic).</summary>
		void SetChunkAnchor(ChunkCoordinates coords);

		void RemoveAnchor(System.Numerics.Vector3 worldPosition);

		void RemoveChunkAnchor(ChunkCoordinates coords);

		void ClearAnchors();

		/// <summary>Runs one streaming pass, honoring per-frame load/unload budgets.</summary>
		void Process();

		/// <summary>Optional serializer; when set, unloads save dirty chunks and loads try to restore.</summary>
		IChunkSerializer<TCell> Serializer { get; set; }
	}
}
