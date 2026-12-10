using HereticalSolutions.DI;

namespace HereticalSolutions.FloatingOrigin.DI
{
	/// <summary>
	/// Registers the default floating-origin composition. The concrete provider and
	/// <see cref="IWorldOffsetProvider"/> resolve to the same shared instance on every
	/// supported DI backend because both registrations use that explicit instance.
	/// </summary>
	/// <remarks>
	/// Binding constructs the default policy and provider eagerly. Hosts that need a
	/// custom policy must replace the composed provider registrations as well; replacing
	/// only <see cref="IRebasePolicy"/> does not reconfigure an existing provider.
	/// </remarks>
	[Binder(
		priority: 10,
		bindTargets: new[]
		{
			typeof(IRebasePolicy),
			typeof(WorldOffsetProvider),
			typeof(IWorldOffsetProvider)
		},
		module: "FloatingOrigin")]
	public class FloatingOriginBinder : IBinder
	{
		public void Bind(IRegistrationContainer container)
		{
			var policy = new ThresholdRebasePolicy();
			var provider = new WorldOffsetProvider(policy);

			container.RegisterInstance<IRebasePolicy>(policy);
			container.RegisterInstance<WorldOffsetProvider>(provider);
			container.RegisterInstance<IWorldOffsetProvider>(provider);
		}
	}
}
