using System.Collections.Generic;

namespace HereticalSolutions.Repositories.Factories
{
	/// <summary>
	/// Builds dictionary-backed repositories and instance repositories.
	/// Method names keep the backing prefix: adding a backing later means
	/// adding a method, never breaking the contract.
	/// </summary>
	public interface IRepositoryFactory
	{
		/// <summary>
		/// Builds an empty dictionary-backed repository with the default
		/// equality comparer.
		/// </summary>
		IRepository<TKey, TValue> BuildDictionaryRepository<TKey, TValue>();

		/// <summary>
		/// Builds an empty dictionary-backed repository with a custom key
		/// equality comparer. The comparer defines what "duplicate" means.
		/// </summary>
		IRepository<TKey, TValue> BuildDictionaryRepository<TKey, TValue>(
			IEqualityComparer<TKey> comparer);

		/// <summary>
		/// Builds an empty dictionary-backed instance repository
		/// (<see cref="System.Type"/> → <see cref="object"/> registry with
		/// generic sugar).
		/// </summary>
		IInstanceRepository BuildDictionaryInstanceRepository();
	}
}
