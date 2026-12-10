using HereticalSolutions.Logging;
using HereticalSolutions.Synchronization.Time.TimerManagers;

namespace HereticalSolutions.ObjectPools.Decorators.Timers.Factories
{
	/// <summary>
	/// Builds timer decorators.
	/// </summary>
	public sealed class TimerDecoratorPoolFactory
	{
		/// <summary>A shared instance (stateless).</summary>
		public static readonly TimerDecoratorPoolFactory Instance =
			new TimerDecoratorPoolFactory();

		private TimerDecoratorPoolFactory()
		{
		}

		/// <summary>Builds a sync lease timer decorator.</summary>
		public TimerDecoratorLeasePool<T> BuildTimerDecoratorLeasePool<T>(
			ILeasePool<T> innerPool,
			ITimerManager timerManager,
			float defaultDuration,
			ILogger logger)
			=> new TimerDecoratorLeasePool<T>(
				innerPool,
				timerManager,
				defaultDuration,
				logger);
	}
}
