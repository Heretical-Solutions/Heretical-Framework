namespace HereticalSolutions.AssetPipeline.Archives
{
	/// <summary>
	/// <see cref="IAssetArchiveSource"/> over the local filesystem: opens
	/// <see cref="FileArchive"/> instances for local <see cref="ArchiveLocator"/>s.
	/// </summary>
	public sealed class FileArchiveSource : IAssetArchiveSource
	{
		/// <inheritdoc/>
		public IAssetArchive Open(ArchiveLocator locator)
		{
			return new FileArchive(locator);
		}
	}
}
