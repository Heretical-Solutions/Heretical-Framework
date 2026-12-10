namespace HereticalSolutions.Repositories.Factories
{
	/// <summary>
	/// Builds thread-safe repositories (lock-guarded wrappers over the base
	/// implementations; returned as the base
	/// <see cref="IRepository{TKey, TValue}"/> /
	/// <see cref="IInstanceRepository"/> contracts). Method names keep the
	/// backing prefix: adding a backing later means adding a method, never
	/// breaking the contract.
	/// </summary>
	public interface IConcurrentRepositoryFactory
	{
		/// <summary>
		/// Builds a thread-safe repository over the dictionary backing.
		/// </summary>
		IRepository<TKey, TValue> BuildConcurrentDictionaryRepository<TKey, TValue>();

		/// <summary>
		/// Builds a thread-safe repository over the B+ tree backing.
		/// </summary>
		IRepository<TKey, TValue> BuildConcurrentBPlusTreeRepository<TKey, TValue>();

		/// <summary>
		/// Builds a thread-safe instance repository over the dictionary
		/// backing.
		/// </summary>
		IInstanceRepository BuildConcurrentDictionaryInstanceRepository();
	}
}
