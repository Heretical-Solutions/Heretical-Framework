using HereticalSolutions.DI;
using HereticalSolutions.Bags.Factories;
using HereticalSolutions.Delegates;
using HereticalSolutions.Delegates.Factories;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;
using HereticalSolutions.ObjectPools.DI;

namespace HereticalSolutions.Delegates.DI
{
	/// <summary>
	/// DI binder for the Delegates module. Registers the publisher/subscription
	/// factories over the pool/bag contracts, plus the null-root logger resolver that
	/// downstream modules (Synchronization, Messaging) depend on.
	/// </summary>
	/// <remarks>
	/// Registers the targets above over the pool/bag contracts:
	/// <see cref="IPoolCoreFactory"/> resolves from <see cref="ObjectPoolsBinder"/>
	/// via the declared binder dependency, and the concrete
	/// <see cref="NonAllocBagFactory"/> supplies
	/// <see cref="INonAllocBagFactory"/>.
	/// </remarks>
	[Binder(priority: 10,
		bindTargets: new[]
		{
			typeof(ILoggerResolver),
			typeof(INonAllocBagFactory),
			typeof(IPublisherFactory),
			typeof(ISubscriptionFactory)
		},
		dependencies: new[] { typeof(ObjectPoolsBinder) },
		module: "Delegates")]
	public class DelegatesBinder : IBinder
	{
		public void Bind(IRegistrationContainer container)
		{
			// Null-root logger resolver (logger-less; hosts override). Downstream contract.
			container.RegisterInstance<ILoggerResolver>(
				new LoggerResolver(null, null, true));

			// Accepted non-alloc bag factory (replaces the dropped V1 concrete bag factory).
			container.RegisterSingleton<INonAllocBagFactory, NonAllocBagFactory>();

			// V2 publisher factory: pool from ObjectPools.DI, bag + logger from this binder.
			container.RegisterFactory<IPublisherFactory>(ctx => new PublisherFactory(
				ctx.Resolve<IPoolCoreFactory>(),
				ctx.Resolve<INonAllocBagFactory>(),
				ctx.Resolve<ILoggerResolver>()));

			// V2 subscription factory: logger only.
			container.RegisterFactory<ISubscriptionFactory>(ctx => new SubscriptionFactory(
				ctx.Resolve<ILoggerResolver>()));
		}
	}
}
