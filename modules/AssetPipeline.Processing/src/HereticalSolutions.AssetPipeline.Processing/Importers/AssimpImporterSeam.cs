using System;
using System.Collections.Generic;

namespace HereticalSolutions.AssetPipeline.Processing.Importers
{
	/// <summary>
	/// Documented seam for the Assimp-based mesh/material/animation importer
	/// (FBX / glTF / OBJ / …). Assimp's native binding is tooling-side work and is
	/// deliberately not part of this engine-agnostic package: an Assimp-backed
	/// importer is pulled in by a tools assembly beside the editor layer, never by
	/// this package.
	///
	/// <para>The contract an Assimp importer must fulfill is exactly
	/// <see cref="IAssetImporter"/> over in-memory bytes: Assimp supports
	/// importing directly from memory with a format hint
	/// (<c>aiImportFileFromMemory</c> or a Silk.NET <c>ReadFileFromMemory</c>
	/// equivalent) — import is memory-based, never a temp-file workaround; any
	/// format Assimp cannot load from memory is an importer limitation, never a
	/// reason to touch the filesystem. Until such an importer lands, model files
	/// fall to the Raw fallback importer (explicitly, not silently).</para>
	///
	/// <para>Registration is a composition-root act:
	/// <c>registry.Register(new AssimpImporter(...))</c> — the registry accepts any
	/// <see cref="IAssetImporter"/>; nothing in the pipeline knows or cares whether
	/// an importer is managed or native-backed.</para>
	/// </summary>
	public static class AssimpImporterSeam
	{
		/// <summary>
		/// Extensions the Assimp importer will claim when it lands. Recorded here
		/// so tracker/bake planning can reason about model sources without the
		/// native binding present.
		/// </summary>
		public static readonly IReadOnlyList<string> PlannedExtensions = new[]
		{
			".fbx", ".gltf", ".glb", ".obj", ".dae",
		};
	}
}
