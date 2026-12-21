using System;

namespace HereticalSolutions.AssetPipeline.Processing.Importers
{
	/// <summary>
	/// Capabilities an importer can declare. A single source file may yield
	/// multiple capabilities (e.g. an .fbx yields Mesh, Material, Texture, and
	/// Animation). There is no particle capability: particle-effect files (e.g.
	/// .efk) fall to the Raw fallback importer.
	/// </summary>
	[Flags]
	public enum EImporterCapability
	{
		/// <summary>No capabilities.</summary>
		None = 0,

		/// <summary>Produces mesh nodes.</summary>
		Mesh = 1 << 0,

		/// <summary>Produces material nodes.</summary>
		Material = 1 << 1,

		/// <summary>Produces texture nodes.</summary>
		Texture = 1 << 2,

		/// <summary>Produces animation nodes.</summary>
		Animation = 1 << 3,

		/// <summary>Produces audio payloads.</summary>
		Audio = 1 << 4,

		/// <summary>Produces skeleton nodes.</summary>
		Skeleton = 1 << 5,

		/// <summary>Produces scene nodes.</summary>
		Scene = 1 << 6,

		/// <summary>
		/// Raw pass-through: the source bytes are the product. Importers that
		/// cannot decode meaningfully declare Raw — silence is forbidden; never
		/// stub quietly.
		/// </summary>
		Raw = 1 << 7,
	}
}
