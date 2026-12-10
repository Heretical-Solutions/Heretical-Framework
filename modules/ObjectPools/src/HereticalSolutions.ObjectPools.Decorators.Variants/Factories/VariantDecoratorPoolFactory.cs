using System.Collections.Generic;

using HereticalSolutions.Logging;
using HereticalSolutions.RandomGeneration;
using HereticalSolutions.Repositories;

namespace HereticalSolutions.ObjectPools.Decorators.Variants.Factories
{
	/// <summary>
	/// Builds variant routers.
	/// </summary>
	public sealed class VariantDecoratorPoolFactory
	{
		/// <summary>A shared instance (stateless).</summary>
		public static readonly VariantDecoratorPoolFactory Instance =
			new VariantDecoratorPoolFactory();

		private VariantDecoratorPoolFactory()
		{
		}

		/// <summary>Builds a variant router over the given child-pool repository.</summary>
		public VariantDecoratorLeasePool<T> BuildVariantDecoratorLeasePool<T>(
			IRepository<int, ILeasePool<T>> childPools,
			List<VariantContainer<T>> variants,
			IRandomGenerator randomGenerator,
			ILogger logger)
			=> new VariantDecoratorLeasePool<T>(
				childPools,
				variants,
				randomGenerator,
				logger);
	}
}
