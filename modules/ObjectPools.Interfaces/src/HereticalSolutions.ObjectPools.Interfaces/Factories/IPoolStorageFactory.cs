namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Builds storage strategies.
	/// </summary>
	public interface IPoolStorageFactory
	{
		/// <summary>
		/// Builds a storage strategy of the requested kind.
		/// </summary>
		/// <typeparam name="T">The element type.</typeparam>
		/// <param name="kind">The storage kind.</param>
		/// <param name="initialCapacity">Initial capacity hint.</param>
		IPoolStorage<T> Build<T>(
			EPoolStorageKind kind,
			int initialCapacity);
	}
}
