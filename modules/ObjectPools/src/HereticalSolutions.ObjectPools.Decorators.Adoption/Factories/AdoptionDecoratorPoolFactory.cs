namespace HereticalSolutions.ObjectPools.Decorators.Adoption.Factories
{
	/// <summary>
	/// Builds adoption decorators.
	/// </summary>
	public sealed class AdoptionDecoratorPoolFactory
	{
		/// <summary>A shared instance (stateless).</summary>
		public static readonly AdoptionDecoratorPoolFactory Instance =
			new AdoptionDecoratorPoolFactory();

		private AdoptionDecoratorPoolFactory()
		{
		}

		/// <summary>Builds a sync lease adoption decorator.</summary>
		public AdoptionDecoratorLeasePool<T> BuildAdoptionDecoratorLeasePool<T>(
			ILeasePool<T> innerPool)
			=> new AdoptionDecoratorLeasePool<T>(innerPool);

		/// <summary>Builds an async lease adoption decorator.</summary>
		public AdoptionDecoratorAsyncLeasePool<T> BuildAdoptionDecoratorAsyncLeasePool<T>(
			IAsyncLeasePool<T> innerPool)
			=> new AdoptionDecoratorAsyncLeasePool<T>(innerPool);
	}
}
