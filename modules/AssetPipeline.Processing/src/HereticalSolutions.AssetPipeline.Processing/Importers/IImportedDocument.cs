using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.Processing.DTOs;

namespace HereticalSolutions.AssetPipeline.Processing.Importers
{
	/// <summary>
	/// The intermediate, format-aware representation produced by an importer:
	/// typed DTO nodes with name-based intra-document dependencies and raw
	/// payloads.
	/// </summary>
	public interface IImportedDocument
	{
		/// <summary>Virtual path of the source that was imported.</summary>
		string SourcePath { get; }

		/// <summary>File extension of the source (lowercase, with dot).</summary>
		string SourceExtension { get; }

		/// <summary>Tracker-assigned guid of the source.</summary>
		System.Guid SourceGuid { get; }

		/// <summary>Aggregate capabilities present in this document.</summary>
		EImporterCapability Capabilities { get; }

		/// <summary>Flat list of all nodes in the document (deterministic order).</summary>
		IReadOnlyList<ImportedNode> Nodes { get; }
	}

	/// <summary>
	/// One node of an imported document: a logical sub-asset (mesh, material,
	/// texture, animation clip, skeleton, scene) carrying its typed DTO and its
	/// serialized byte payload. Dependencies are name-based inside the document.
	/// </summary>
	public sealed class ImportedNode
	{
		/// <summary>Creates the node.</summary>
		public ImportedNode(
			string name,
			EDtoKind kind,
			IDto dto,
			byte[] data,
			string[] dependencies)
		{
			Name = name ?? string.Empty;
			Kind = kind;
			Dto = dto;
			Data = data;
			Dependencies = dependencies != null ? (string[])dependencies.Clone() : new string[0];
		}

		/// <summary>Node name (unique inside the document).</summary>
		public string Name { get; }

		/// <summary>DTO kind tag of this node.</summary>
		public EDtoKind Kind { get; }

		/// <summary>
		/// The typed DTO, or null for Raw nodes (their bytes are the payload).
		/// </summary>
		public IDto Dto { get; }

		/// <summary>
		/// Serialized payload bytes: <see cref="DtoBinarySerializer"/> output for
		/// typed nodes, the raw source bytes for Raw nodes.
		/// </summary>
		public byte[] Data { get; }

		/// <summary>
		/// Dependencies on other nodes in the same document, by name.
		/// </summary>
		public string[] Dependencies { get; }
	}
}
