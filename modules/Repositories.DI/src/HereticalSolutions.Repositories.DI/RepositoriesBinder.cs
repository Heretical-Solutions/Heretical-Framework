using HereticalSolutions.DI;
using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.Repositories.DI
{
	/// <summary>
	/// DI binder for the Repositories module. Registers the module's factories.
	/// </summary>
	[Binder(priority: 10, bindTargets: new[] { typeof(IRepositoryFactory), typeof(RepositoryFactory) }, module: "Repositories")]
	public class RepositoriesBinder : IBinder
	{
		public void Bind(IRegistrationContainer container)
		{
			// RepositoryFactory's ctor takes an ILoggerResolver (optional). Bind via factory
			// with a null resolver (logger-less); hosts override with a real resolver.
			container.RegisterFactory<RepositoryFactory>(_ => new RepositoryFactory(null));
			// Interface resolves the same instance.
			container.RegisterFactory<IRepositoryFactory>(ctx => ctx.Resolve<RepositoryFactory>());
		}
	}
}
