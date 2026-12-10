using HereticalSolutions.Bags.Factories;
using HereticalSolutions.Delegates;
using HereticalSolutions.Delegates.Factories;
using HereticalSolutions.ObjectPools.Factories;

namespace HereticalSolutions.FSM.Tests
{
	/// <summary>
	/// Test publisher factory. Builds the real merged publishers over the
	/// non-allocating bag and pool infrastructure so tests exercise the
	/// production event surface.
	/// </summary>
	public class TestSubscribableFactory : IPublisherFactory
	{
		private readonly PublisherFactory publisherFactory;

		public TestSubscribableFactory()
		{
			publisherFactory = new PublisherFactory(
				new PoolCoreFactory(),
				new NonAllocBagFactory(),
				null);
		}

		public IPinger BuildPinger()
		{
			return publisherFactory.BuildPinger();
		}

		public IBroadcasterSingleArg<T1> BuildBroadcasterSingleArg<T1>()
		{
			return publisherFactory.BuildBroadcasterSingleArg<T1>();
		}

		public IBroadcasterTwoArgs<T1, T2> BuildBroadcasterTwoArgs<T1, T2>()
		{
			return publisherFactory.BuildBroadcasterTwoArgs<T1, T2>();
		}

		public IBroadcasterThreeArgs<T1, T2, T3> BuildBroadcasterThreeArgs<T1, T2, T3>()
		{
			return publisherFactory.BuildBroadcasterThreeArgs<T1, T2, T3>();
		}
	}
}
