using UnityEngine;

namespace HereticalSolutions.ObjectPools.Decorators.Unity.Factories
{
	/// <summary>
	/// Builds Unity GameObject decorators.
	/// </summary>
	public sealed class UnityDecoratorPoolFactory
	{
		/// <summary>A shared instance (stateless).</summary>
		public static readonly UnityDecoratorPoolFactory Instance =
			new UnityDecoratorPoolFactory();

		private UnityDecoratorPoolFactory()
		{
		}

		/// <summary>Builds a plain GameObject decorator.</summary>
		public GameObjectDecoratorPool BuildGameObjectDecoratorPool(
			IPool<GameObject> innerPool,
			Transform poolParentTransform)
			=> new GameObjectDecoratorPool(innerPool, poolParentTransform);

		/// <summary>Builds a lease GameObject decorator.</summary>
		public GameObjectDecoratorLeasePool BuildGameObjectDecoratorLeasePool(
			ILeasePool<GameObject> innerPool,
			Transform poolParentTransform)
			=> new GameObjectDecoratorLeasePool(innerPool, poolParentTransform);
	}
}
