using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.ObjectPools.Decorators.Cleanup
{
	/// <summary>
	/// Calls <see cref="ICleanuppable.Cleanup"/> on each lease's
	/// <see cref="IPoolLease{T}.Value"/> after pop and before push (lease pool
	/// variant).
	/// </summary>
	/// <typeparam name="T">The value type.</typeparam>
	public sealed class CleanupDecoratorLeasePool<T>
		: ADecoratorLeasePool<T>
	{
		public CleanupDecoratorLeasePool(
			ILeasePool<T> innerPool)
			: base(innerPool)
		{
		}

		/// <inheritdoc/>
		protected override void OnAfterPop(
			IPoolLease<T> lease,
			IPoolPopArgument[] args)
		{
			if (lease != null && lease.Value is ICleanuppable cleanuppable)
				cleanuppable.Cleanup();
		}

		/// <inheritdoc/>
		protected override void OnBeforePush(
			IPoolLease<T> lease)
		{
			if (lease != null && lease.Value is ICleanuppable cleanuppable)
				cleanuppable.Cleanup();
		}
	}
}
