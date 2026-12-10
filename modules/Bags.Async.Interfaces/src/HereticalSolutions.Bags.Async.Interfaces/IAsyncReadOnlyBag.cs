using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.Bags.Async
{
	/// <summary>
	/// Read-only view of an async bag: an expandable, non-indexed
	/// collection whose operations may be asynchronous (e.g. backed by a
	/// remote store). In-memory implementations complete synchronously.
	/// </summary>
	/// <typeparam name="T">The type of the instances in the bag.</typeparam>
	public interface IAsyncReadOnlyBag<T>
	{
		/// <summary>
		/// Attempts to peek at an instance in the bag without removing it.
		/// The element returned is arbitrary (shipped implementations return
		/// the oldest pushed item — an implementation property, not a
		/// contract).
		/// </summary>
		/// <returns>
		/// <c>(true, instance)</c> if the bag is not empty;
		/// <c>(false, default)</c> otherwise.
		/// </returns>
		Task<(bool Success, T Instance)> PeekAsync(
			CancellationToken cancellationToken = default);

		/// <summary>
		/// The number of contained instances (duplicates counted).
		/// </summary>
		Task<int> GetCountAsync(
			CancellationToken cancellationToken = default);

		/// <summary>
		/// A point-in-time snapshot of the current contents. Snapshots are
		/// the remote-friendly analogue of live enumeration: mutating the
		/// bag does not affect the returned array.
		/// </summary>
		Task<T[]> GetAllAsync(
			CancellationToken cancellationToken = default);
	}
}
