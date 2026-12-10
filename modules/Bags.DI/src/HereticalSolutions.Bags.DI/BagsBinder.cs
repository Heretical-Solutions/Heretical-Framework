using HereticalSolutions.DI;
using HereticalSolutions.Bags.Factories;

namespace HereticalSolutions.Bags.DI
{
	/// <summary>
	/// DI binder for the Bags module. Registers the module's factories.
	/// </summary>
	[Binder(priority: 10, bindTargets: new[] { typeof(IBagFactory) }, module: "Bags")]
	public class BagsBinder : IBinder
	{
		public void Bind(IRegistrationContainer container)
		{
			container.RegisterSingleton<IBagFactory, BagFactory>();
		}
	}
}
