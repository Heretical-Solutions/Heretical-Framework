using HereticalSolutions.DI;
using HereticalSolutions.Delegates;
using HereticalSolutions.Delegates.DI;
using HereticalSolutions.ObjectPools;
using HereticalSolutions.ObjectPools.DI;
using HereticalSolutions.Synchronization.Time.Factories;
using HereticalSolutions.Synchronization.Time.TimerManagers.Factories;
using HereticalSolutions.Synchronization.Time.Timers.Factories;

namespace HereticalSolutions.Synchronization.DI
{
	/// <summary>
	/// DI binder for the Synchronization module. Registers the timer, time-updater,
	/// and timer-manager factories, resolving <see cref="IPublisherFactory"/> and
	/// <see cref="ISubscriptionFactory"/> from <see cref="DelegatesBinder"/> and
	/// <see cref="IPoolCoreFactory"/> from <see cref="ObjectPoolsBinder"/> via the
	/// declared binder dependencies.
	/// </summary>
	/// <remarks>
	/// Depends on <see cref="DelegatesBinder"/> for the publisher/subscription
	/// factories and <see cref="ObjectPoolsBinder"/> for the pool core factory.
	/// Priority 20, module "Synchronization"; the wall-clock timer factory is
	/// intentionally not registered.
	/// </remarks>
	[Binder(priority: 20,
		bindTargets: new[]
		{
			typeof(TimerFactory),
			typeof(TimeUpdaterFactory),
			typeof(TimerManagerFactory)
		},
		dependencies: new[] { typeof(DelegatesBinder), typeof(ObjectPoolsBinder) },
		module: "Synchronization")]
	public class SynchronizationBinder : IBinder
	{
		public void Bind(IRegistrationContainer container)
		{
			container.RegisterFactory<TimerFactory>(ctx => new TimerFactory(
				ctx.Resolve<IPublisherFactory>(),
				ctx.Resolve<ISubscriptionFactory>()));

			container.RegisterFactory<TimeUpdaterFactory>(ctx => new TimeUpdaterFactory(
				ctx.Resolve<ISubscriptionFactory>(),
				ctx.Resolve<IPublisherFactory>(),
				ctx.Resolve<TimerFactory>()));

			container.RegisterFactory<TimerManagerFactory>(ctx => new TimerManagerFactory(
				ctx.Resolve<TimeUpdaterFactory>(),
				ctx.Resolve<TimerFactory>(),
				ctx.Resolve<ISubscriptionFactory>(),
				ctx.Resolve<IPoolCoreFactory>()));
		}
	}
}
