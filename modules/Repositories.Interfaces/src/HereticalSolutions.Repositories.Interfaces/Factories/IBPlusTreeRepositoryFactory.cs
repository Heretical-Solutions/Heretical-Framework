using HereticalSolutions.Collections;

namespace HereticalSolutions.Repositories.Factories
{
	/// <summary>
	/// Builds B+ tree–backed repositories. Method names keep the backing
	/// prefix: adding a backing later means adding a method, never breaking
	/// the contract.
	/// </summary>
	/// <remarks>
	/// The B+ tree orders keys via
	/// <see cref="System.Collections.Generic.Comparer{T}.Default"/> — keys
	/// must be meaningfully comparable. Its repositories enumerate keys and
	/// values in key order (an implementation property, not a contract
	/// promise).
	/// </remarks>
	public interface IBPlusTreeRepositoryFactory
	{
		/// <summary>
		/// Builds an empty B+ tree–backed repository with a default-degree
		/// tree.
		/// </summary>
		IRepository<TKey, TValue> BuildBPlusTreeRepository<TKey, TValue>();

		/// <summary>
		/// Builds a B+ tree–backed repository over a provided tree map
		/// (used as-is, not copied).
		/// </summary>
		IRepository<TKey, TValue> BuildBPlusTreeRepository<TKey, TValue>(
			IBPlusTreeMap<TKey, TValue> database);
	}
}
