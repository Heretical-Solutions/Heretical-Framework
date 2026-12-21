using UnityEngine;

using HereticalSolutions.ObjectPools.Builders;
using HereticalSolutions.ObjectPools.Decorators.Unity.Factories;

namespace HereticalSolutions.ObjectPools.Decorators.Unity.Builders
{
	/// <summary>
	/// Builder extensions for the Unity GameObject decorator.
	/// </summary>
	public static class UnityDecoratorPoolBuilder
	{
		/// <summary>
		/// Wraps a lease GameObject pool in a Unity decorator (activate + transform
		/// args on pop; deactivate + re-parent + reset on push).
		/// </summary>
		public static LeaseObjectPoolBuilder<GameObject> DecoratedWithUnityPool(
			this LeaseObjectPoolBuilder<GameObject> builder,
			UnityDecoratorPoolFactory factory,
			Transform poolParentTransform = null)
		{
			builder.Context.FinalBuildSteps.Add(
				(ctx) =>
				{
					ctx.CurrentPool = factory.BuildGameObjectDecoratorLeasePool(
						ctx.CurrentPool,
						poolParentTransform);
				});

			return builder;
		}

		/// <summary>
		/// Wraps a plain GameObject pool in a Unity decorator.
		/// </summary>
		public static ObjectPoolBuilder<GameObject> DecoratedWithUnityPool(
			this ObjectPoolBuilder<GameObject> builder,
			UnityDecoratorPoolFactory factory,
			Transform poolParentTransform = null)
		{
			builder.Context.FinalBuildSteps.Add(
				(ctx) =>
				{
					ctx.CurrentPool = factory.BuildGameObjectDecoratorPool(
						ctx.CurrentPool,
						poolParentTransform);
				});

			return builder;
		}
	}
}
