using HereticalSolutions.DI;

namespace HereticalSolutions.Splines.DI
{
	/// <summary>
	/// DI binder for the Splines module. Registers the spline factory.
	/// </summary>
	[Binder(
		priority: 10,
		bindTargets: new[] { typeof(ISplineFactory) },
		module: "Splines")]
	public class SplinesBinder : IBinder
	{
		public void Bind(IRegistrationContainer container)
		{
			container.RegisterSingleton<ISplineFactory, SplineFactory>();
		}
	}
}
