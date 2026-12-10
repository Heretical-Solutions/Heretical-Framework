using HereticalSolutions.DI;
using HereticalSolutions.ObjectPools;
using HereticalSolutions.ObjectPools.Factories;

namespace HereticalSolutions.ObjectPools.DI
{
	/// <summary>
	/// DI binder for the ObjectPools module. Registers the pool core, storage, and
	/// lease factories; downstream modules resolve the registered
	/// <see cref="IPoolCoreFactory"/>.
	/// </summary>
	[Binder(priority: 20,
		bindTargets: new[]
		{
			typeof(IPoolCoreFactory),
			typeof(IPoolStorageFactory),
			typeof(IPoolLeaseFactory)
		},
		module: "ObjectPools")]
	public class ObjectPoolsBinder : IBinder
	{
		public void Bind(IRegistrationContainer container)
		{
			container.RegisterSingleton<IPoolCoreFactory, PoolCoreFactory>();
			container.RegisterSingleton<IPoolStorageFactory, PoolStorageFactory>();
			// PoolLeaseFactory is a singleton with a private ctor — bind its shared instance.
			container.RegisterInstance<IPoolLeaseFactory>(PoolLeaseFactory.Instance);
		}
	}
}
