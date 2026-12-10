using System.Collections.Generic;

using HereticalSolutions.Logging;
using HereticalSolutions.Repositories;

namespace HereticalSolutions.ObjectPools.Decorators
{
	/// <summary>
	/// Base class for multi-pool routers (Address, Variants). A router is not a
	/// wrapper around a single inner pool — it multiplexes across several child
	/// pools keyed by <typeparamref name="TKey"/>. Subclasses supply key extraction
	/// (from pop arguments / lease metadata) and pop selection; this base handles
	/// child registration and push-routing.
	/// </summary>
	/// <typeparam name="TKey">The child-pool key type.</typeparam>
	/// <typeparam name="T">The value type.</typeparam>
	public abstract class CompositePoolRouter<TKey, T>
		: ILeasePool<T>,
		  LifetimeManagement.ICleanuppable,
		  System.IDisposable
	{
		/// <summary>Child pools by key.</summary>
		protected readonly IRepository<TKey, ILeasePool<T>> childPools;

		/// <summary>Logger for routing errors.</summary>
		protected readonly ILogger logger;

		protected CompositePoolRouter(
			IRepository<TKey, ILeasePool<T>> childPools,
			ILogger logger)
		{
			this.childPools = childPools;
			this.logger = logger;
		}

		/// <summary>The child pools by key.</summary>
		public IRepository<TKey, ILeasePool<T>> ChildPools => childPools;

		#region ILeasePool

		/// <inheritdoc/>
		public IPoolLease<T> Pop()
		{
			return Pop(null);
		}

		/// <inheritdoc/>
		public IPoolLease<T> Pop(
			IPoolPopArgument[] args)
		{
			TKey key = SelectKey(args);

			if (!childPools.TryGet(key, out var childPool))
			{
				throw new PoolException(
					$"CompositePoolRouter<{typeof(TKey).Name}, {typeof(T).Name}>.Pop: no child pool registered for key '{key}'.");
			}

			var lease = childPool.Pop(args);

			StampMetadata(lease, key);

			return lease;
		}

		/// <inheritdoc/>
		public bool TryPop(
			out IPoolLease<T> lease)
		{
			TKey key = SelectKey(null);

			if (!childPools.TryGet(key, out var childPool))
			{
				lease = null;

				return false;
			}

			bool took = childPool.TryPop(out lease);

			if (took)
				StampMetadata(lease, key);

			return took;
		}

		/// <inheritdoc/>
		public void Push(
			IPoolLease<T> lease)
		{
			TKey key = ExtractKeyFromLease(lease);

			if (!childPools.TryGet(key, out var childPool))
			{
				logger?.LogError(
					$"CompositePoolRouter<{typeof(TKey).Name}, {typeof(T).Name}>.Push: no child pool for key '{key}'.");

				throw new ForeignElementException(
					$"Lease pushed to router has no registered child pool for key '{key}'.");
			}

			childPool.Push(lease);
		}

		/// <inheritdoc/>
		public bool TryAdopt(
			T externalValue,
			out IPoolLease<T> lease)
		{
			TKey key = SelectKey(null);

			if (!childPools.TryGet(key, out var childPool))
			{
				lease = null;

				return false;
			}

			bool adopted = childPool.TryAdopt(externalValue, out lease);

			if (adopted)
				StampMetadata(lease, key);

			return adopted;
		}

		#endregion

		#region Abstract / virtual members

		/// <summary>
		/// Selects the child-pool key for a pop, from the pop arguments (or by the
		/// router's own selection logic, e.g. weighted random, when no argument is
		/// present).
		/// </summary>
		protected abstract TKey SelectKey(
			IPoolPopArgument[] args);

		/// <summary>
		/// Extracts the child-pool key from a lease's metadata on push.
		/// </summary>
		protected abstract TKey ExtractKeyFromLease(
			IPoolLease<T> lease);

		/// <summary>
		/// Stamps the lease's metadata with the key it was popped from, so a later
		/// push routes back to the same child.
		/// </summary>
		protected abstract void StampMetadata(
			IPoolLease<T> lease,
			TKey key);

		#endregion

		#region Child management

		/// <summary>Registers a child pool under a key.</summary>
		public virtual void AddChild(
			TKey key,
			ILeasePool<T> pool)
		{
			childPools.Add(key, pool);
		}

		/// <summary>Removes a child pool by key.</summary>
		public virtual bool RemoveChild(
			TKey key)
		{
			return childPools.TryRemove(key);
		}

		#endregion

		#region ICleanuppable / IDisposable

		/// <inheritdoc/>
		public virtual void Cleanup()
		{
			foreach (var childPool in childPools.Values)
			{
				if (childPool is LifetimeManagement.ICleanuppable cleanuppable)
					cleanuppable.Cleanup();
			}
		}

		/// <inheritdoc/>
		public virtual void Dispose()
		{
			foreach (var childPool in childPools.Values)
			{
				if (childPool is System.IDisposable disposable)
					disposable.Dispose();
			}
		}

		#endregion
	}
}
