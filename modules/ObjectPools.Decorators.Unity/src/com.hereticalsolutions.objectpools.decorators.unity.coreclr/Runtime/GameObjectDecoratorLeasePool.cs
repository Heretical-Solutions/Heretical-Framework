using UnityEngine;

namespace HereticalSolutions.ObjectPools.Decorators.Unity
{
	/// <summary>
	/// Lease GameObject pool decorator. Applies transform arguments and activates the
	/// lease's <see cref="IPoolLease{T}.Value"/> on pop; deactivates, re-parents, and
	/// resets local transform on push. Behaves identically to
	/// <see cref="GameObjectDecoratorPool"/> (fixes the earlier inconsistency).
	/// </summary>
	public sealed class GameObjectDecoratorLeasePool
		: ADecoratorLeasePool<GameObject>
	{
		private readonly Transform poolParentTransform;

		public GameObjectDecoratorLeasePool(
			ILeasePool<GameObject> innerPool,
			Transform poolParentTransform)
			: base(innerPool)
		{
			this.poolParentTransform = poolParentTransform;
		}

		/// <inheritdoc/>
		protected override void OnAfterPop(
			IPoolLease<GameObject> lease,
			IPoolPopArgument[] args)
		{
			if (lease == null)
				return;

			GameObjectTransformApplier.OnPop(lease.Value, args);
		}

		/// <inheritdoc/>
		protected override void OnBeforePush(
			IPoolLease<GameObject> lease)
		{
			if (lease == null)
				return;

			GameObjectTransformApplier.OnPush(lease.Value, poolParentTransform);
		}
	}
}
