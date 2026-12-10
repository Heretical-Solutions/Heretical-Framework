using System;

using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools.Builders;
using HereticalSolutions.ObjectPools.Decorators.Address.Factories;
using HereticalSolutions.Repositories;
using HereticalSolutions.UUID.Generation;
using HereticalSolutions.UUID.Mapping;

namespace HereticalSolutions.ObjectPools.Decorators.Address.Builders
{
	/// <summary>
	/// Builder extensions for the Address router. Enumerates child contexts, builds
	/// a child lease pool per address, and registers each under its address string.
	/// </summary>
	public static class AddressDecoratorPoolBuilder
	{
		/// <summary>
		/// Builds an address router over child lease pools described by
		/// <paramref name="parentContext"/>.
		/// </summary>
		/// <typeparam name="TUUID">The UUID type.</typeparam>
		/// <typeparam name="T">The value type.</typeparam>
		/// <typeparam name="TParentContext">The parent settings type.</typeparam>
		/// <typeparam name="TChildContext">The per-address settings type.</typeparam>
		/// <param name="builder">The parent lease pool builder.</param>
		/// <param name="parentContext">The parent settings.</param>
		/// <param name="getChildrenCount">Number of addressed children.</param>
		/// <param name="getChildContext">Per-child settings by index.</param>
		/// <param name="getAddress">Per-child address string.</param>
		/// <param name="getChildPoolBuilder">A configured child builder per address (its <c>Build()</c> is called).</param>
		/// <param name="factory">The address factory.</param>
		/// <param name="childPools">The child-pool repository backing the router.</param>
		/// <param name="uuidRegistry">The address↔UUID registry.</param>
		/// <param name="uuidAllocationController">The UUID allocator.</param>
		/// <param name="logger">Optional logger.</param>
		public static LeaseObjectPoolBuilder<T> DecoratedWithAddresses<
			TUUID,
			T,
			TParentContext,
			TChildContext>(
				this LeaseObjectPoolBuilder<T> builder,

				TParentContext parentContext,
				Func<TParentContext, int> getChildrenCount,
				Func<TParentContext, int, TChildContext> getChildContext,
				Func<TChildContext, string> getAddress,
				Func<TChildContext, LeaseObjectPoolBuilder<T>> getChildPoolBuilder,

				AddressDecoratorPoolFactory factory,
				IRepository<TUUID, ILeasePool<T>> childPools,
				IUUIDRegistry<TUUID> uuidRegistry,
				IUUIDAllocationController<TUUID> uuidAllocationController,
				ILogger logger = null)
			where TUUID : struct
		{
			builder.Context.FinalBuildSteps.Add(
				(ctx) =>
				{
					var router = factory.BuildAddressDecoratorLeasePool<TUUID, T>(
						childPools,
						uuidRegistry,
						uuidAllocationController,
						logger ?? ctx.Logger);

					int childrenCount = getChildrenCount(parentContext);

					for (int i = 0; i < childrenCount; i++)
					{
						var childContext = getChildContext(parentContext, i);

						string address = getAddress(childContext);

						var childPoolBuilder = getChildPoolBuilder(childContext);

						var childPool = childPoolBuilder.Build();

						if (!router.AddPool(address, childPool))
						{
							(logger ?? ctx.Logger)?.LogError(
								$"AddressDecoratorPoolBuilder: failed to register child pool at address '{address}'.");
						}
					}

					ctx.CurrentPool = router;
				});

			return builder;
		}
	}
}
