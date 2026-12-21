using System;
using System.Collections.Generic;

namespace HereticalSolutions.AssetPipeline.Processing.Importers
{
	/// <summary>
	/// Base contract for one source format importer (the byte-oriented import
	/// contract). Importers are tools-side only, never in player builds.
	/// </summary>
	public interface IAssetImporter
	{
		/// <summary>
		/// File extensions this importer handles (lowercase, with dot),
		/// e.g. <c>".fbx"</c>, <c>".ppm"</c>.
		/// </summary>
		IReadOnlyList<string> HandledExtensions { get; }

		/// <summary>Capabilities this importer can produce.</summary>
		EImporterCapability Capabilities { get; }

		/// <summary>
		/// Cheap magic-byte sniff over the source's header bytes (not a path):
		/// returns true when this importer can decode the payload. The registry
		/// uses it for disambiguation when several importers claim an extension
		/// and to validate the extension-dispatched choice.
		/// </summary>
		bool Probe(ReadOnlySpan<byte> header);

		/// <summary>
		/// Parses the in-memory source into an imported document. Throws
		/// <see cref="AssetImporterException"/> when the payload cannot be decoded
		/// meaningfully — silence is forbidden.
		/// </summary>
		IImportedDocument Import(ImportSource source, IImportContext context);
	}
}
