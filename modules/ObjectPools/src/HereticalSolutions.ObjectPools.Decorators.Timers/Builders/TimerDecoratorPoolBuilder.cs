using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools.Builders;
using HereticalSolutions.ObjectPools.Decorators.Timers.Factories;
using HereticalSolutions.Synchronization.Time.TimerManagers;

namespace HereticalSolutions.ObjectPools.Decorators.Timers.Builders
{
	/// <summary>
	/// Builder extensions for the timer decorator.
	/// </summary>
	public static class TimerDecoratorPoolBuilder
	{
		/// <summary>
		/// Wraps a sync lease pool in a timer decorator (auto-return after
		/// <paramref name="defaultDuration"/> seconds; negative disables).
		/// </summary>
		public static LeaseObjectPoolBuilder<T> DecoratedWithTimers<T>(
			this LeaseObjectPoolBuilder<T> builder,
			TimerDecoratorPoolFactory factory,
			ITimerManager timerManager,
			float defaultDuration,
			ILogger logger = null)
		{
			builder.Context.FinalBuildSteps.Add(
				(ctx) =>
				{
					ctx.CurrentPool = factory.BuildTimerDecoratorLeasePool(
						ctx.CurrentPool,
						timerManager,
						defaultDuration,
						logger ?? ctx.Logger);
				});

			return builder;
		}
	}
}
