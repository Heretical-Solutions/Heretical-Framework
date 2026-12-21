namespace HereticalSolutions.MeshGeneration.IO
{
	/// <summary>
	/// Hand-rolled exporter routing to the fallback writers.
	/// </summary>
	public sealed class FallbackMeshExporter : IMeshExporter
	{
		public void Export(MeshData mesh, string path, EMeshFormat format)
		{
			switch (format)
			{
				case EMeshFormat.Obj:
					FallbackMeshWriters.WriteObj(mesh, path);
					break;

				case EMeshFormat.StlBinary:
					FallbackMeshWriters.WriteStlBinary(mesh, path);
					break;

				case EMeshFormat.StlAscii:
					FallbackMeshWriters.WriteStlAscii(mesh, path);
					break;

				case EMeshFormat.Ply:
					FallbackMeshWriters.WritePly(mesh, path);
					break;

				default:
					throw new System.NotSupportedException(
						$"Fallback exporter does not support {format}. " +
						"Use OBJ, STL, or PLY, or use the assimp backend.");
			}
		}
	}
}
