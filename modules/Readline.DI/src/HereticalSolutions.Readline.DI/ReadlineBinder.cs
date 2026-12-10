using HereticalSolutions.DI;
using HereticalSolutions.Readline;

namespace HereticalSolutions.Readline.DI
{
	/// <summary>
	/// DI binder for the Readline module. Registers the command registry; the console itself
	/// is host-driven (Unity console vs. Silk console) and bound per-host.
	/// </summary>
	[Binder(priority: 10,
		bindTargets: new[] { typeof(ICommandRegistry) },
		module: "Readline")]
	public class ReadlineBinder : IBinder
	{
		public void Bind(IRegistrationContainer container)
		{
			container.RegisterSingleton<ICommandRegistry, CommandRegistry>();
		}
	}
}
