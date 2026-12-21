namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// Backend seam for opening archives: file storage or remote delivery. The
	/// runtime manager consumes any of them identically.
	/// </summary>
	public interface IAssetArchiveSource
	{
		/// <summary>
		/// Opens the archive identified by <paramref name="locator"/>. The directory
		/// is read eagerly; payload bytes stay lazy.
		/// </summary>
		IAssetArchive Open(ArchiveLocator locator);
	}
}
