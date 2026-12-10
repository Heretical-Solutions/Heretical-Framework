using HereticalSolutions.DI;
using HereticalSolutions.BidirectionalMaps.Factories;

namespace HereticalSolutions.BidirectionalMaps.DI
{
	/// <summary>
	/// DI binder for the BidirectionalMaps module. Registers the module's factories.
	/// </summary>
	[Binder(priority: 10, bindTargets: new[] { typeof(IBidirectionalMapFactory) }, module: "BidirectionalMaps")]
	public class BidirectionalMapsBinder : IBinder
	{
		public void Bind(IRegistrationContainer container)
		{
			container.RegisterSingleton<IBidirectionalMapFactory, BidirectionalMapFactory>();
		}
	}
}
