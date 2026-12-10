using System.Collections;

namespace HereticalSolutions.ObjectPools.Decorators.Cleanup
{
	/// <summary>
	/// Clears each lease's <see cref="IPoolLease{T}.Value"/> when it implements
	/// <see cref="IList"/> (lease pool variant).
	/// </summary>
	/// <typeparam name="T">The value type.</typeparam>
	public sealed class ListCleanupDecoratorLeasePool<T>
		: ADecoratorLeasePool<T>
	{
		public ListCleanupDecoratorLeasePool(
			ILeasePool<T> innerPool)
			: base(innerPool)
		{
		}

		/// <inheritdoc/>
		protected override void OnAfterPop(
			IPoolLease<T> lease,
			IPoolPopArgument[] args)
		{
			if (lease != null && lease.Value is IList list)
				list.Clear();
		}

		/// <inheritdoc/>
		protected override void OnBeforePush(
			IPoolLease<T> lease)
		{
			if (lease != null && lease.Value is IList list)
				list.Clear();
		}
	}
}
