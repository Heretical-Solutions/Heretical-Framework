namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// A medium (or the serializer delegating to its current medium) that has a
	/// persistent IO destination (file, prefs key, isolated storage file).
	/// </summary>
	public interface IHasIODestination
	{
		/// <summary>Creates the destination if it does not exist (including directories).</summary>
		void EnsureIODestinationExists();

		/// <summary>Whether the destination currently exists.</summary>
		bool IODestinationExists();

		/// <summary>Creates the destination, failing if it already exists.</summary>
		void CreateIODestination();

		/// <summary>Deletes the destination if it exists.</summary>
		void EraseIODestination();
	}
}
