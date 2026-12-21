namespace HereticalSolutions.AssetPipeline.Processing.Importers
{
	/// <summary>
	/// Context handed to an importer during a single import operation.
	/// Deliberately minimal: importers are pure stream-to-document functions —
	/// no filesystem, no VFS, no asset-manager access.
	/// </summary>
	public interface IImportContext
	{
	}
}
