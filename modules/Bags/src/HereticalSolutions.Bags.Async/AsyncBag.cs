using System;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Bags.Async
{
	/// <summary>
	/// In-memory <see cref="IAsyncBag{T}"/>: an async adapter over the
	/// synchronous base bag. Operations complete synchronously
	/// (<see cref="Task.FromResult{TResult}"/>); the cancellation token is
	/// honoured before each operation. Remote or otherwise IO-bound
	/// backings implement <see cref="IAsyncBag{T}"/> directly — this class
	/// is the in-memory reference implementation.
	/// </summary>
	/// <remarks>
	/// Thread-safety matches the wrapped instance: wrap a
	/// <c>Bags.Concurrent</c> bag for multi-threaded use.
	/// </remarks>
	/// <typeparam name="T">The type of the instances in the bag.</typeparam>
	public class AsyncBag<T>
		: IAsyncBag<T>
	{
		private readonly IBag<T> innerBag;

		public AsyncBag(
			IBag<T> innerBag)
		{
			this.innerBag = innerBag;
		}

		#region IAsyncBag

		/// <inheritdoc/>
		public Task<bool> PushAsync(
			T instance,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerBag.Push(instance));
		}

		/// <inheritdoc/>
		public Task<bool> PopAsync(
			T instance,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerBag.Pop(instance));
		}

		/// <inheritdoc/>
		public Task ClearAsync(
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			innerBag.Clear();

			return Task.CompletedTask;
		}

		#endregion

		#region IAsyncReadOnlyBag

		/// <inheritdoc/>
		public Task<(bool Success, T Instance)> PeekAsync(
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			bool success = innerBag.Peek(
				out T instance);

			return Task.FromResult(
				(success, instance));
		}

		/// <inheritdoc/>
		public Task<int> GetCountAsync(
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			return Task.FromResult(
				innerBag.Count);
		}

		/// <inheritdoc/>
		public Task<T[]> GetAllAsync(
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();

			var snapshot = new T[innerBag.Count];

			int index = 0;

			foreach (var item in innerBag.All)
			{
				snapshot[index] = item;

				index++;
			}

			return Task.FromResult(snapshot);
		}

		#endregion

		#region ICleanuppable

		/// <inheritdoc/>
		public void Cleanup()
		{
			innerBag.Cleanup();
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public void Dispose()
		{
			innerBag.Dispose();
		}

		#endregion
	}
}
