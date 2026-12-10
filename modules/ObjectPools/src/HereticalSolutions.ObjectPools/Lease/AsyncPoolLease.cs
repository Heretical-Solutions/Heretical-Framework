using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Metadata;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Async variant of <see cref="PoolLease{T}"/>. Self-return
	/// (<see cref="Push"/>) is async and honours the async tail's cancellation.
	/// </summary>
	/// <typeparam name="T">The value type.</typeparam>
	public class AsyncPoolLease<T>
		: IAsyncPoolLease<T>,
		  IAsyncPoolLeaseInternal<T>,
		  ICleanuppable,
		  System.IDisposable
	{
		private IAsyncLeasePool<T> pool;

		private EPoolLeaseStatus status;

		public AsyncPoolLease(
			IMetadata metadata)
		{
			Metadata = metadata;

			status = EPoolLeaseStatus.UNINITIALIZED;

			pool = null;
		}

		#region IAsyncPoolLease

		/// <inheritdoc/>
		public T Value { get; set; }

		/// <inheritdoc/>
		public EPoolLeaseStatus Status => status;

		/// <inheritdoc/>
		public IMetadata Metadata { get; }

		/// <inheritdoc/>
		public async Task Push(
			AsyncExecutionContext asyncContext)
		{
			if (status != EPoolLeaseStatus.POPPED)
				return;

			if (pool == null)
			{
				throw new PoolException(
					$"AsyncPoolLease<{typeof(T).Name}>.Push: pool reference not set (SetPool was not called by the builder).");
			}

			await pool.Push(this, asyncContext).ConfigureAwait(false);
		}

		#endregion

		#region IAsyncPoolLeaseInternal

		/// <inheritdoc/>
		public IAsyncLeasePool<T> Pool => pool;

		/// <inheritdoc/>
		public void SetPool(
			IAsyncLeasePool<T> value)
		{
			if (pool != null)
			{
				throw new PoolException(
					$"AsyncPoolLease<{typeof(T).Name}>.SetPool: pool reference is set-once and has already been set.");
			}

			pool = value;
		}

		/// <inheritdoc/>
		public void SetStatus(
			EPoolLeaseStatus value)
		{
			status = value;
		}

		#endregion

		#region ICleanuppable / IDisposable

		/// <summary>Cleans up the value and metadata.</summary>
		public virtual void Cleanup()
		{
			if (Value is ICleanuppable cleanuppableValue)
				cleanuppableValue.Cleanup();

			if (Metadata is ICleanuppable cleanuppableMetadata)
				cleanuppableMetadata.Cleanup();
		}

		/// <summary>Disposes the value and metadata.</summary>
		public virtual void Dispose()
		{
			if (Value is System.IDisposable disposableValue)
				disposableValue.Dispose();

			if (Metadata is System.IDisposable disposableMetadata)
				disposableMetadata.Dispose();
		}

		#endregion
	}
}
