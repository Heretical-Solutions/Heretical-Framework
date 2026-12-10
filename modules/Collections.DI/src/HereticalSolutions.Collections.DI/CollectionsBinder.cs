using HereticalSolutions.DI;
using HereticalSolutions.Collections;
using HereticalSolutions.Collections.Factories;

namespace HereticalSolutions.Collections.DI
{
	/// <summary>
	/// DI binder for the Collections module. Registers the module's factory.
	/// </summary>
	[Binder(priority: 10, bindTargets: new[] { typeof(ICollectionFactory) }, module: "Collections")]
	public class CollectionsBinder : IBinder
	{
		public void Bind(IRegistrationContainer container)
		{
			container.RegisterSingleton<ICollectionFactory, CollectionFactory>();
		}
	}
}
