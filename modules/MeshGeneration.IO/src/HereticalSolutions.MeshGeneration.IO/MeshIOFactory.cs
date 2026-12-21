namespace HereticalSolutions.MeshGeneration.IO
{
	/// <summary>
	/// IO factory: picks the assimp backend when the native binary is
	/// available, otherwise falls back to the hand-rolled writers.
	/// </summary>
	/// <remarks>
	/// Assimp import and export both use the native library when
	/// available; the fallback writers remain for hosts without it and for
	/// formats assimp cannot write.
	/// </remarks>
	public class MeshIOFactory : IMeshIOFactory
	{
		public bool IsNativeAvailable => AssimpBootstrap.IsNativeAvailable;

		public IMeshExporter CreateExporter()
		{
			if (IsNativeAvailable)
			{
				return new AssimpMeshExporter();
			}

			return new FallbackMeshExporter();
		}

		public IMeshImporter CreateImporter()
		{
			if (!IsNativeAvailable)
			{
				throw new System.InvalidOperationException(
					"Assimp native binary is not available; import requires it.");
			}

			return new AssimpMeshImporter();
		}

		public IMeshExporter CreateFallbackExporter()
		{
			return new FallbackMeshExporter();
		}
	}
}
