using UnityEngine;

namespace HereticalSolutions.ObjectPools.Decorators.Unity
{
	/// <summary>
	/// Plain (non-lease) GameObject pool decorator. Applies transform arguments and
	/// activates on pop; deactivates, re-parents, and resets local transform on push.
	/// </summary>
	public sealed class GameObjectDecoratorPool
		: ADecoratorPool<GameObject>
	{
		private readonly Transform poolParentTransform;

		public GameObjectDecoratorPool(
			IPool<GameObject> innerPool,
			Transform poolParentTransform)
			: base(innerPool)
		{
			this.poolParentTransform = poolParentTransform;
		}

		/// <inheritdoc/>
		protected override void OnAfterPop(
			GameObject element,
			IPoolPopArgument[] args)
		{
			GameObjectTransformApplier.OnPop(element, args);
		}

		/// <inheritdoc/>
		protected override void OnBeforePush(
			GameObject element)
		{
			GameObjectTransformApplier.OnPush(element, poolParentTransform);
		}
	}
}
