using HereticalSolutions.DI;

namespace HereticalSolutions.IK.DI
{
	/// <summary>
	/// DI binder for the IK module. Registers the IK solver factory.
	/// </summary>
	[Binder(
		priority: 10,
		bindTargets: new[] { typeof(IKSolverFactory) },
		module: "IK")]
	public class IKBinder : IBinder
	{
		public void Bind(IRegistrationContainer container)
		{
			container.RegisterSingleton<IKSolverFactory, DefaultIKSolverFactory>();
		}
	}
}
