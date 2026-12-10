using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.BidirectionalMaps.Async
{
	/// <summary>
	/// In-memory <see cref="IAsyncBidirectionalMap{TLeft, TRight}"/>: an
	/// async adapter over the synchronous base map. Operations complete
	/// synchronously; the cancellation token is honoured before each
	/// operation. Remote or otherwise IO-bound backings implement
	/// <see cref="IAsyncBidirectionalMap{TLeft, TRight}"/> directly — this
	/// class is the in-memory reference implementation.
	/// </summary>
	/// <remarks>
	/// Thread-safety matches the wrapped instance: wrap a
	/// <c>BidirectionalMaps.Concurrent</c> map for multi-threaded use.
	/// </remarks>
	/// <typeparam name="TLeft">The type of the left values.</typeparam>
	/// <typeparam name="TRight">The type of the right values.</typeparam>
	public class AsyncBidirectionalMap<TLeft, TRight>
		: IAsyncBidirectionalMap<TLeft, TRight>
	{
		private readonly IBidirectionalMap<TLeft, TRight> innerMap;

		public AsyncBidirectionalMap(
			IBidirectionalMap<TLeft, TRight> innerMap)
		{
			this.innerMap = innerMap;
		}

		#region IAsyncBidirectionalMap

		/// <inheritdoc/>
		public Task AddAsync(
			TLeft leftValue,
			TRight rightValue,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			innerMap.Add(
				leftValue,
				rightValue);

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public Task<bool> TryAddAsync(
			TLeft leftValue,
			TRight rightValue,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerMap.TryAdd(
					leftValue,
					rightValue));
		}

		/// <inheritdoc/>
		public Task UpdateByLeftAsync(
			TLeft leftValue,
			TRight rightValue,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			innerMap.UpdateByLeft(
				leftValue,
				rightValue);

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public Task UpdateByRightAsync(
			TLeft leftValue,
			TRight rightValue,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			innerMap.UpdateByRight(
				leftValue,
				rightValue);

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public Task<bool> TryUpdateByLeftAsync(
			TLeft leftValue,
			TRight rightValue,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerMap.TryUpdateByLeft(
					leftValue,
					rightValue));
		}

		/// <inheritdoc/>
		public Task<bool> TryUpdateByRightAsync(
			TLeft leftValue,
			TRight rightValue,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerMap.TryUpdateByRight(
					leftValue,
					rightValue));
		}

		/// <inheritdoc/>
		public Task AddOrUpdateByLeftAsync(
			TLeft leftValue,
			TRight rightValue,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			innerMap.AddOrUpdateByLeft(
				leftValue,
				rightValue);

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public Task AddOrUpdateByRightAsync(
			TLeft leftValue,
			TRight rightValue,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			innerMap.AddOrUpdateByRight(
				leftValue,
				rightValue);

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public Task RemoveByLeftAsync(
			TLeft leftValue,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			innerMap.RemoveByLeft(leftValue);

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public Task RemoveByRightAsync(
			TRight rightValue,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			innerMap.RemoveByRight(rightValue);

			return Task.CompletedTask;
		}

		/// <inheritdoc/>
		public Task<bool> TryRemoveByLeftAsync(
			TLeft leftValue,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerMap.TryRemoveByLeft(leftValue));
		}

		/// <inheritdoc/>
		public Task<bool> TryRemoveByRightAsync(
			TRight rightValue,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerMap.TryRemoveByRight(rightValue));
		}

		/// <inheritdoc/>
		public Task ClearAsync(
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			innerMap.Clear();

			return Task.CompletedTask;
		}

		#endregion

		#region IAsyncReadOnlyBidirectionalMap

		/// <inheritdoc/>
		public Task<bool> HasLeftAsync(
			TLeft key,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerMap.HasLeft(key));
		}

		/// <inheritdoc/>
		public Task<bool> HasRightAsync(
			TRight key,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerMap.HasRight(key));
		}

		/// <inheritdoc/>
		public Task<TRight> GetRightAsync(
			TLeft key,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerMap.GetRight(key));
		}

		/// <inheritdoc/>
		public Task<TLeft> GetLeftAsync(
			TRight key,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerMap.GetLeft(key));
		}

		/// <inheritdoc/>
		public Task<(bool Success, TRight Value)> TryGetRightAsync(
			TLeft key,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			bool success = innerMap.TryGetRight(
				key,
				out TRight value);

			return Task.FromResult(
				(success, value));
		}

		/// <inheritdoc/>
		public Task<(bool Success, TLeft Value)> TryGetLeftAsync(
			TRight key,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			bool success = innerMap.TryGetLeft(
				key,
				out TLeft value);

			return Task.FromResult(
				(success, value));
		}

		/// <inheritdoc/>
		public Task<int> GetCountAsync(
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerMap.Count);
		}

		/// <inheritdoc/>
		public Task<KeyValuePair<TLeft, TRight>[]> GetPairsAsync(
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			var snapshot = new List<KeyValuePair<TLeft, TRight>>(
				innerMap.Pairs);

			return Task.FromResult(
				snapshot.ToArray());
		}

		/// <inheritdoc/>
		public Task<TLeft[]> GetLeftValuesAsync(
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			var snapshot = new List<TLeft>(
				innerMap.LeftValues);

			return Task.FromResult(
				snapshot.ToArray());
		}

		/// <inheritdoc/>
		public Task<TRight[]> GetRightValuesAsync(
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			var snapshot = new List<TRight>(
				innerMap.RightValues);

			return Task.FromResult(
				snapshot.ToArray());
		}

		#endregion

		#region ICleanuppable

		/// <inheritdoc/>
		public void Cleanup()
		{
			innerMap.Cleanup();
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public void Dispose()
		{
			innerMap.Dispose();
		}

		#endregion
	}
}
