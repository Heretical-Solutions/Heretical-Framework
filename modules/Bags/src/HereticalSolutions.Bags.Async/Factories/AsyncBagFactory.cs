using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.Bags.Factories;

namespace HereticalSolutions.Bags.Async.Factories
{
	/// <summary>
	/// Builds in-memory async bags: async adapters over instances produced
	/// by the base factories.
	/// </summary>
	public class AsyncBagFactory
		: IAsyncBagFactory
	{
		private readonly BagFactory bagFactory;

		private readonly NonAllocBagFactory nonAllocBagFactory;

		public AsyncBagFactory(
			BagFactory bagFactory,
			NonAllocBagFactory nonAllocBagFactory)
		{
			this.bagFactory = bagFactory;

			this.nonAllocBagFactory = nonAllocBagFactory;
		}

		#region IAsyncBagFactory

		/// <inheritdoc/>
		public Task<IAsyncBag<T>> BuildAsyncLinkedListBag<T>(
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			IAsyncBag<T> result = new AsyncBag<T>(
				bagFactory.BuildLinkedListBag<T>());

			return Task.FromResult(result);
		}

		/// <inheritdoc/>
		public Task<IAsyncBag<T>> BuildAsyncNonAllocLinkedListBag<T>(
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			IAsyncBag<T> result = new AsyncBag<T>(
				nonAllocBagFactory.BuildNonAllocLinkedListBag<T>());

			return Task.FromResult(result);
		}

		#endregion
	}
}
