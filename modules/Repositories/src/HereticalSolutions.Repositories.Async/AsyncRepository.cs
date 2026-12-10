using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.Repositories.Async
{
	/// <summary>
	/// In-memory <see cref="IAsyncRepository{TKey, TValue}"/>: an async
	/// adapter over a synchronous base repository of ANY backing. Operations
	/// complete synchronously; the cancellation token is honoured before
	/// each operation. Remote or otherwise IO-bound backings implement
	/// <see cref="IAsyncRepository{TKey, TValue}"/> directly — this class is
	/// the in-memory reference implementation.
	/// </summary>
	/// <remarks>
	/// Thread-safety matches the wrapped instance: wrap a
	/// <c>Repositories.Concurrent</c> repository for multi-threaded use.
	/// </remarks>
	/// <typeparam name="TKey">The type of the keys in the repository.</typeparam>
	/// <typeparam name="TValue">The type of the values in the repository.</typeparam>
	public class AsyncRepository<TKey, TValue>
		: IAsyncRepository<TKey, TValue>
	{
		private readonly IRepository<TKey, TValue> innerRepository;

		public AsyncRepository(
			IRepository<TKey, TValue> innerRepository)
		{
			this.innerRepository = innerRepository;
		}

		#region IAsyncRepository

		/// <inheritdoc/>
		public Task AddAsync(
			TKey key,
			TValue value,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			innerRepository.Add(
				key,
				value);

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public Task<bool> TryAddAsync(
			TKey key,
			TValue value,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerRepository.TryAdd(
					key,
					value));
		}

		/// <inheritdoc/>
		public Task UpdateAsync(
			TKey key,
			TValue value,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			innerRepository.Update(
				key,
				value);

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public Task<bool> TryUpdateAsync(
			TKey key,
			TValue value,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerRepository.TryUpdate(
					key,
					value));
		}

		/// <inheritdoc/>
		public Task AddOrUpdateAsync(
			TKey key,
			TValue value,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			innerRepository.AddOrUpdate(
				key,
				value);

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public Task RemoveAsync(
			TKey key,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			innerRepository.Remove(key);

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public Task<bool> TryRemoveAsync(
			TKey key,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerRepository.TryRemove(key));
		}

		/// <inheritdoc/>
		public Task ClearAsync(
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			innerRepository.Clear();

			return Task.CompletedTask;
		}

		#endregion

		#region IAsyncReadOnlyRepository

		/// <inheritdoc/>
		public Task<bool> HasAsync(
			TKey key,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerRepository.Has(key));
		}

		/// <inheritdoc/>
		public Task<TValue> GetAsync(
			TKey key,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerRepository.Get(key));
		}

		/// <inheritdoc/>
		public Task<(bool Success, TValue Value)> TryGetAsync(
			TKey key,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			bool success = innerRepository.TryGet(
				key,
				out TValue value);

			return Task.FromResult(
				(success, value));
		}

		/// <inheritdoc/>
		public Task<int> GetCountAsync(
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerRepository.Count);
		}

		/// <inheritdoc/>
		public Task<TKey[]> GetKeysAsync(
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			var snapshot = new List<TKey>(
				innerRepository.Keys);

			return Task.FromResult(
				snapshot.ToArray());
		}

		/// <inheritdoc/>
		public Task<TValue[]> GetValuesAsync(
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			var snapshot = new List<TValue>(
				innerRepository.Values);

			return Task.FromResult(
				snapshot.ToArray());
		}

		#endregion

		#region ICleanuppable

		/// <inheritdoc/>
		public void Cleanup()
		{
			innerRepository.Cleanup();
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public void Dispose()
		{
			innerRepository.Dispose();
		}

		#endregion
	}
}
