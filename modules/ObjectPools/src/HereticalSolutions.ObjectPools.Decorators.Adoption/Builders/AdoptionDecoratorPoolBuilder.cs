using HereticalSolutions.ObjectPools.Builders;
using HereticalSolutions.ObjectPools.Decorators.Adoption.Factories;

namespace HereticalSolutions.ObjectPools.Decorators.Adoption.Builders
{
	/// <summary>
	/// Builder extensions for the adoption decorator.
	/// </summary>
	public static class AdoptionDecoratorPoolBuilder
	{
		/// <summary>Wraps a sync lease pool in an adoption decorator.</summary>
		public static LeaseObjectPoolBuilder<T> DecoratedWithAdoption<T>(
			this LeaseObjectPoolBuilder<T> builder,
			AdoptionDecoratorPoolFactory factory)
		{
			builder.Context.FinalBuildSteps.Add(
				(ctx) =>
				{
					ctx.CurrentPool = factory.BuildAdoptionDecoratorLeasePool(
						ctx.CurrentPool);
				});

			return builder;
		}
	}
}
