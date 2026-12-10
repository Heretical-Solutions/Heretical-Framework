using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools.Builders;
using HereticalSolutions.ObjectPools.Decorators.Variants.Factories;
using HereticalSolutions.RandomGeneration;
using HereticalSolutions.Repositories;

namespace HereticalSolutions.ObjectPools.Decorators.Variants.Builders
{
	/// <summary>
	/// Builder extensions for the Variants router. Enumerates child contexts, builds
	/// a child lease pool per variant, and registers each with its selection weight.
	/// </summary>
	public static class VariantDecoratorPoolBuilder
	{
		/// <summary>
		/// Builds a weighted-random router over child lease pools described by
		/// <paramref name="parentContext"/>.
		/// </summary>
		/// <typeparam name="T">The value type.</typeparam>
		/// <typeparam name="TParentContext">The parent settings type.</typeparam>
		/// <typeparam name="TChildContext">The per-variant settings type.</typeparam>
		/// <param name="builder">The parent lease pool builder.</param>
		/// <param name="parentContext">The parent settings.</param>
		/// <param name="getChildrenCount">Number of variants.</param>
		/// <param name="getChildContext">Per-variant settings by index.</param>
		/// <param name="getChance">Per-variant selection weight.</param>
		/// <param name="getChildPoolBuilder">A configured child builder per variant (its <c>Build()</c> is called).</param>
		/// <param name="factory">The variant factory.</param>
		/// <param name="childPools">The child-pool repository backing the router.</param>
		/// <param name="randomGenerator">The random generator for weighted selection.</param>
		/// <param name="logger">Optional logger.</param>
		public static LeaseObjectPoolBuilder<T> DecoratedWithVariants<
			T,
			TParentContext,
			TChildContext>(
				this LeaseObjectPoolBuilder<T> builder,

				TParentContext parentContext,
				Func<TParentContext, int> getChildrenCount,
				Func<TParentContext, int, TChildContext> getChildContext,
				Func<TChildContext, float> getChance,
				Func<TChildContext, LeaseObjectPoolBuilder<T>> getChildPoolBuilder,

				VariantDecoratorPoolFactory factory,
				IRepository<int, ILeasePool<T>> childPools,
				IRandomGenerator randomGenerator,
				ILogger logger = null)
		{
			builder.Context.FinalBuildSteps.Add(
				(ctx) =>
				{
					var variants = new List<VariantContainer<T>>();

					var router = factory.BuildVariantDecoratorLeasePool<T>(
						childPools,
						variants,
						randomGenerator,
						logger ?? ctx.Logger);

					int childrenCount = getChildrenCount(parentContext);

					for (int i = 0; i < childrenCount; i++)
					{
						var childContext = getChildContext(parentContext, i);

						float chance = getChance(childContext);

						var childPoolBuilder = getChildPoolBuilder(childContext);

						var childPool = childPoolBuilder.Build();

						router.AddVariant(i, chance, childPool);
					}

					ctx.CurrentPool = router;
				});

			return builder;
		}
	}
}
