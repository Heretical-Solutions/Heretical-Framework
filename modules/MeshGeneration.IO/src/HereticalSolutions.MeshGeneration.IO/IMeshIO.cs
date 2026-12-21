namespace HereticalSolutions.MeshGeneration.IO
{
	public interface IMeshExporter
	{
		void Export(MeshData mesh, string path, EMeshFormat format);
	}

	public interface IMeshImporter
	{
		/// <summary>One entry per assimp mesh node (submeshes).</summary>
		MeshData[] Import(string path);
	}

	public interface IMeshIOFactory
	{
		/// <summary>True when the assimp native binary resolved.</summary>
		bool IsNativeAvailable { get; }

		IMeshExporter CreateExporter();

		IMeshImporter CreateImporter();

		/// <summary>Hand-rolled fallback writers (OBJ/STL/PLY), no native dependency.</summary>
		IMeshExporter CreateFallbackExporter();
	}
}
