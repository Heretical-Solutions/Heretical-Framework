using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.ObjectPools.Decorators
{
	/// <summary>
	/// Base class for sync lease pool decorators. Wraps an inner
	/// <see cref="ILeasePool{T}"/>; hooks receive the lease. Forwards
	/// <see cref="TryAdopt"/> so adoption works through the decorator stack.
	/// </summary>
	/// <typeparam name="T">The value type.</typeparam>
	public abstract class ADecoratorLeasePool<T>
		: ILeasePool<T>,
		  ICleanuppable,
		  System.IDisposable
	{
		/// <summary>The wrapped inner lease pool.</summary>
		protected readonly ILeasePool<T> innerPool;

		protected ADecoratorLeasePool(
			ILeasePool<T> innerPool)
		{
			this.innerPool = innerPool;
		}

		/// <summary>The wrapped inner lease pool.</summary>
		public ILeasePool<T> InnerPool => innerPool;

		#region ILeasePool

		/// <inheritdoc/>
		public virtual IPoolLease<T> Pop()
		{
			OnBeforePop(null);

			var result = innerPool.Pop();

			OnAfterPop(result, null);

			return result;
		}

		/// <inheritdoc/>
		public virtual IPoolLease<T> Pop(
			IPoolPopArgument[] args)
		{
			OnBeforePop(args);

			var result = innerPool.Pop(args);

			OnAfterPop(result, args);

			return result;
		}

		/// <inheritdoc/>
		public virtual bool TryPop(
			out IPoolLease<T> lease)
		{
			bool took = innerPool.TryPop(out lease);

			if (took)
				OnAfterPop(lease, null);

			return took;
		}

		/// <inheritdoc/>
		public virtual void Push(
			IPoolLease<T> lease)
		{
			OnBeforePush(lease);

			innerPool.Push(lease);

			OnAfterPush(lease);
		}

		/// <inheritdoc/>
		public virtual bool TryAdopt(
			T externalValue,
			out IPoolLease<T> lease)
		{
			return innerPool.TryAdopt(externalValue, out lease);
		}

		#endregion

		#region Hooks

		/// <summary>Called before a pop.</summary>
		protected virtual void OnBeforePop(
			IPoolPopArgument[] args)
		{
		}

		/// <summary>Called after a successful pop.</summary>
		protected virtual void OnAfterPop(
			IPoolLease<T> lease,
			IPoolPopArgument[] args)
		{
		}

		/// <summary>Called before a push.</summary>
		protected virtual void OnBeforePush(
			IPoolLease<T> lease)
		{
		}

		/// <summary>Called after a push.</summary>
		protected virtual void OnAfterPush(
			IPoolLease<T> lease)
		{
		}

		#endregion

		#region ICleanuppable / IDisposable

		/// <inheritdoc/>
		public virtual void Cleanup()
		{
			if (innerPool is ICleanuppable cleanuppable)
				cleanuppable.Cleanup();
		}

		/// <inheritdoc/>
		public virtual void Dispose()
		{
			if (innerPool is System.IDisposable disposable)
				disposable.Dispose();
		}

		#endregion
	}
}
