namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Controls the medium lifecycle explicitly. The serializer calls these
	/// internally on root operations; manual calls are for advanced scenarios
	/// (e.g. keeping a stream open across multiple operations).
	/// </summary>
	public interface ISerializerWithMediumControls
	{
		/// <summary>Ensures the current command's medium is initialized for reading.</summary>
		void EnsureMediumInitializedForDeserialization();

		/// <summary>Ensures the current command's medium is finalized after reading.</summary>
		void EnsureMediumFinalizedForDeserialization();

		/// <summary>Ensures the current command's medium is initialized for writing.</summary>
		void EnsureMediumInitializedForSerialization();

		/// <summary>Ensures the current command's medium is finalized after writing.</summary>
		void EnsureMediumFinalizedForSerialization();
	}
}
