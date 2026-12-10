using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Metadata;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Base pool lease. Carries the value, lifecycle status, strongly-typed
	/// metadata, and a set-once reference to the pool's outermost layer (injected
	/// by the builder, R2). <see cref="Push()"/> returns the lease to that layer.
	/// </summary>
	/// <typeparam name="T">The value type.</typeparam>
	public class PoolLease<T>
		: IPoolLease<T>,
		  IPoolLeaseInternal<T>,
		  ICleanuppable,
		  System.IDisposable
	{
		private ILeasePool<T> pool;

		private EPoolLeaseStatus status;

		public PoolLease(
			IMetadata metadata)
		{
			Metadata = metadata;

			status = EPoolLeaseStatus.UNINITIALIZED;

			pool = null;
		}

		#region IPoolLease

		/// <inheritdoc/>
		public T Value { get; set; }

		/// <inheritdoc/>
		public EPoolLeaseStatus Status => status;

		/// <inheritdoc/>
		public IMetadata Metadata { get; }

		/// <inheritdoc/>
		public void Push()
		{
			if (status != EPoolLeaseStatus.POPPED)
				return;

			if (pool == null)
			{
				throw new PoolException(
					$"PoolLease<{typeof(T).Name}>.Push: pool reference not set (SetPool was not called by the builder).");
			}

			pool.Push(this);
		}

		#endregion

		#region IPoolLeaseInternal

		/// <inheritdoc/>
		public ILeasePool<T> Pool => pool;

		/// <inheritdoc/>
		public void SetPool(
			ILeasePool<T> value)
		{
			if (pool != null)
			{
				throw new PoolException(
					$"PoolLease<{typeof(T).Name}>.SetPool: pool reference is set-once and has already been set.");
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
