using System;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.Repositories.Async
{
	/// <summary>
	/// In-memory <see cref="IAsyncInstanceRepository"/>: an async adapter
	/// over the synchronous base instance repository. Operations complete
	/// synchronously; the cancellation token is honoured before each
	/// operation. This class is the in-memory reference implementation.
	/// </summary>
	public class AsyncDictionaryInstanceRepository
		: IAsyncInstanceRepository
	{
		private readonly IInstanceRepository innerRepository;

		public AsyncDictionaryInstanceRepository(
			IInstanceRepository innerRepository)
		{
			this.innerRepository = innerRepository;
		}

		#region IAsyncInstanceRepository

		/// <inheritdoc/>
		public Task AddAsync<TValue>(
			TValue value,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			innerRepository.Add<TValue>(value);

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public Task AddAsync(
			Type valueType,
			object valueObject,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			innerRepository.Add(
				valueType,
				valueObject);

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public Task<bool> TryAddAsync<TValue>(
			TValue value,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerRepository.TryAdd<TValue>(value));
		}

		/// <inheritdoc/>
		public Task<bool> TryAddAsync(
			Type valueType,
			object valueObject,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerRepository.TryAdd(
					valueType,
					valueObject));
		}

		/// <inheritdoc/>
		public Task UpdateAsync<TValue>(
			TValue value,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			innerRepository.Update<TValue>(value);

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public Task UpdateAsync(
			Type valueType,
			object valueObject,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			innerRepository.Update(
				valueType,
				valueObject);

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public Task<bool> TryUpdateAsync<TValue>(
			TValue value,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerRepository.TryUpdate<TValue>(value));
		}

		/// <inheritdoc/>
		public Task<bool> TryUpdateAsync(
			Type valueType,
			object valueObject,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerRepository.TryUpdate(
					valueType,
					valueObject));
		}

		/// <inheritdoc/>
		public Task AddOrUpdateAsync<TValue>(
			TValue value,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			innerRepository.AddOrUpdate<TValue>(value);

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public Task AddOrUpdateAsync(
			Type valueType,
			object valueObject,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			innerRepository.AddOrUpdate(
				valueType,
				valueObject);

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public Task RemoveAsync<TValue>(
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			innerRepository.Remove<TValue>();

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public Task RemoveAsync(
			Type valueType,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			innerRepository.Remove(valueType);

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public Task<bool> TryRemoveAsync<TValue>(
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerRepository.TryRemove<TValue>());
		}

		/// <inheritdoc/>
		public Task<bool> TryRemoveAsync(
			Type valueType,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerRepository.TryRemove(valueType));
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

		#region IAsyncReadOnlyInstanceRepository

		/// <inheritdoc/>
		public Task<bool> HasAsync<TValue>(
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerRepository.Has<TValue>());
		}

		/// <inheritdoc/>
		public Task<bool> HasAsync(
			Type valueType,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerRepository.Has(valueType));
		}

		/// <inheritdoc/>
		public Task<TValue> GetAsync<TValue>(
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerRepository.Get<TValue>());
		}

		/// <inheritdoc/>
		public Task<object> GetAsync(
			Type valueType,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerRepository.Get(valueType));
		}

		/// <inheritdoc/>
		public Task<(bool Success, TValue Value)> TryGetAsync<TValue>(
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			bool success = innerRepository.TryGet<TValue>(
				out TValue value);

			return Task.FromResult(
				(success, value));
		}

		/// <inheritdoc/>
		public Task<(bool Success, object Value)> TryGetAsync(
			Type valueType,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			bool success = innerRepository.TryGet(
				valueType,
				out object value);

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
		public Task<Type[]> GetKeysAsync(
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			var snapshot = new System.Collections.Generic.List<Type>(
				innerRepository.Keys);

			return Task.FromResult(
				snapshot.ToArray());
		}

		/// <inheritdoc/>
		public Task<object[]> GetValuesAsync(
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			var snapshot = new System.Collections.Generic.List<object>(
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
