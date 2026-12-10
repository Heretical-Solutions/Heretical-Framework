using HereticalSolutions.ObjectPools.Builders;
using HereticalSolutions.ObjectPools.Decorators.Cleanup.Factories;

namespace HereticalSolutions.ObjectPools.Decorators.Cleanup.Builders
{
	/// <summary>
	/// Builder extensions for cleanup decorators. Each wraps the builder's
	/// <c>CurrentPool</c> in a final build step, so decorators compose in call
	/// order (last applied = outermost).
	/// </summary>
	public static class CleanupDecoratorPoolBuilder
	{
		/// <summary>Wraps a sync plain pool in a cleanup decorator.</summary>
		public static ObjectPoolBuilder<T> DecoratedWithCleanup<T>(
			this ObjectPoolBuilder<T> builder,
			CleanupDecoratorPoolFactory factory)
		{
			builder.Context.FinalBuildSteps.Add(
				(ctx) =>
				{
					ctx.CurrentPool = factory.BuildCleanupDecoratorPool(
						ctx.CurrentPool);
				});

			return builder;
		}

		/// <summary>Wraps a sync plain pool in a list-cleanup decorator.</summary>
		public static ObjectPoolBuilder<T> DecoratedWithListCleanup<T>(
			this ObjectPoolBuilder<T> builder,
			CleanupDecoratorPoolFactory factory)
		{
			builder.Context.FinalBuildSteps.Add(
				(ctx) =>
				{
					// Correctly builds the LIST-cleanup variant (fixes V1 R6).
					ctx.CurrentPool = factory.BuildListCleanupDecoratorPool(
						ctx.CurrentPool);
				});

			return builder;
		}

		/// <summary>Wraps a sync lease pool in a cleanup decorator.</summary>
		public static LeaseObjectPoolBuilder<T> DecoratedWithCleanup<T>(
			this LeaseObjectPoolBuilder<T> builder,
			CleanupDecoratorPoolFactory factory)
		{
			builder.Context.FinalBuildSteps.Add(
				(ctx) =>
				{
					ctx.CurrentPool = factory.BuildCleanupDecoratorLeasePool(
						ctx.CurrentPool);
				});

			return builder;
		}

		/// <summary>Wraps a sync lease pool in a list-cleanup decorator.</summary>
		public static LeaseObjectPoolBuilder<T> DecoratedWithListCleanup<T>(
			this LeaseObjectPoolBuilder<T> builder,
			CleanupDecoratorPoolFactory factory)
		{
			builder.Context.FinalBuildSteps.Add(
				(ctx) =>
				{
					// Correctly builds the LIST-cleanup variant.
					ctx.CurrentPool = factory.BuildListCleanupDecoratorLeasePool(
						ctx.CurrentPool);
				});

			return builder;
		}
	}
}
