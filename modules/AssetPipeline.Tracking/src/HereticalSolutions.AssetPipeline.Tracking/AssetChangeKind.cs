namespace HereticalSolutions.AssetPipeline.Tracking
{
	/// <summary>
	/// The kind of change the tracker classified for a tracked file.
	/// </summary>
	public enum AssetChangeKind
	{
		/// <summary>A new file appeared under a tracker root.</summary>
		Created,

		/// <summary>A tracked file's content changed; hash recomputed.</summary>
		Updated,

		/// <summary>
		/// A tracked file moved to a different folder (its <c>.assetmeta</c>
		/// moved with it, preserving identity).
		/// </summary>
		Moved,

		/// <summary>
		/// A tracked file was renamed inside its folder (its <c>.assetmeta</c>
		/// renamed alongside, preserving identity).
		/// </summary>
		Renamed,

		/// <summary>A tracked file was deleted.</summary>
		Deleted,
	}
}
