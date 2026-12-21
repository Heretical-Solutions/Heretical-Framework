namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Role of one asset inside a cell's asset list.
	/// </summary>
	public enum StreamingAssetRole
	{
		/// <summary>Full-detail geometry of the cell.</summary>
		Geometry = 0,

		/// <summary>Merged/simplified HLOD proxy representation.</summary>
		Proxy = 1,

		/// <summary>Audio content.</summary>
		Audio = 2,

		/// <summary>Additive scene payload.</summary>
		Scene = 3,

		/// <summary>Opaque data payload.</summary>
		Data = 4,
	}
}
