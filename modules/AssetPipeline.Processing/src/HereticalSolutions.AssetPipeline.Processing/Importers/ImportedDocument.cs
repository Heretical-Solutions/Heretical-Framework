using System;
using System.Collections.Generic;

namespace HereticalSolutions.AssetPipeline.Processing.Importers
{
	/// <summary>
	/// Imported-document implementation: immutable node list, deterministic order
	/// (the order the importer produced — registries never sort it).
	/// </summary>
	public sealed class ImportedDocument : IImportedDocument
	{
		private readonly ImportedNode[] nodes;

		/// <summary>Creates the document.</summary>
		public ImportedDocument(
			string sourcePath,
			string sourceExtension,
			Guid sourceGuid,
			EImporterCapability capabilities,
			ImportedNode[] nodes)
		{
			SourcePath = sourcePath ?? string.Empty;
			SourceExtension = sourceExtension ?? string.Empty;
			SourceGuid = sourceGuid;
			Capabilities = capabilities;
			this.nodes = nodes != null ? (ImportedNode[])nodes.Clone() : new ImportedNode[0];
		}

		/// <inheritdoc/>
		public string SourcePath { get; }

		/// <inheritdoc/>
		public string SourceExtension { get; }

		/// <inheritdoc/>
		public Guid SourceGuid { get; }

		/// <inheritdoc/>
		public EImporterCapability Capabilities { get; }

		/// <inheritdoc/>
		public IReadOnlyList<ImportedNode> Nodes
		{
			get { return nodes; }
		}

		/// <summary>The mutable node array view for importer implementations.</summary>
		public ImportedNode[] MutableNodes
		{
			get { return nodes; }
		}
	}
}
