namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// Well-known compression codec ids stored in the archive header and per entry.
	/// Readers select the codec implementation by this id; unknown ids are rejected
	/// explicitly (never silently decompressed wrong).
	/// </summary>
	public enum ArchiveCodecId : byte
	{
		/// <summary>
		/// No compression; stored bytes are the raw payload.
		/// </summary>
		None = 0,

		/// <summary>
		/// LZ4 block compression (K4os.Compression.LZ4). Activated at compile time
		/// by the LZ4_SUPPORT define, matching the Persistence convention.
		/// </summary>
		Lz4 = 1,
	}
}
