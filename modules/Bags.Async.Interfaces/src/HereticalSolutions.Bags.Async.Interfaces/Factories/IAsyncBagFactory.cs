using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.Bags.Async.Factories
{
	/// <summary>
	/// Builds async bag implementations. Method names keep the backing
	/// prefix: adding a backing later means adding a method, never breaking
	/// the contract.
	/// </summary>
	public interface IAsyncBagFactory
	{
		/// <summary>
		/// Builds an async bag over the in-memory linked-list backing
		/// (operations complete synchronously).
		/// </summary>
		Task<IAsyncBag<T>> BuildAsyncLinkedListBag<T>(
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Builds an async bag over the in-memory node-pooled linked-list
		/// backing (operations complete synchronously).
		/// </summary>
		Task<IAsyncBag<T>> BuildAsyncNonAllocLinkedListBag<T>(
			CancellationToken cancellationToken = default);
	}
}
