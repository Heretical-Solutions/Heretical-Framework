using HereticalSolutions.Delegates;
using HereticalSolutions.Logging;
using HereticalSolutions.Synchronization.Time.Timers;
using HereticalSolutions.Synchronization.Time.Timers.Factories;

namespace HereticalSolutions.Synchronization.Time.Factories
{
	/// <summary>
	/// Builds <see cref="TimeUpdater"/> and <see cref="TickUpdater"/> instances with
	/// their publishers and accumulate-mode accumulator timers.
	/// </summary>
	public class TimeUpdaterFactory
	{
		private const string ACCUMULATOR_ID = "Accumulator";

		private readonly ISubscriptionFactory subscriptionFactory;

		private readonly IPublisherFactory publisherFactory;

		private readonly TimerFactory timerFactory;

		private readonly ILoggerResolver loggerResolver;

		public TimeUpdaterFactory(
			ISubscriptionFactory subscriptionFactory,
			IPublisherFactory publisherFactory,
			TimerFactory timerFactory,
			ILoggerResolver loggerResolver = null)
		{
			this.subscriptionFactory = subscriptionFactory;

			this.publisherFactory = publisherFactory;

			this.timerFactory = timerFactory;

			this.loggerResolver = loggerResolver;
		}

		public TimeUpdater BuildTimeUpdater(
			TimeUpdaterDescriptor descriptor)
		{
			var broadcaster = publisherFactory
				.BuildBroadcasterSingleArg<float>();

			var accumulator = timerFactory
				.BuildFloatTimer(
					ACCUMULATOR_ID);

			accumulator.Accumulate = true;

			return new TimeUpdater(
				descriptor,
				broadcaster,
				subscriptionFactory,
				accumulator,
				loggerResolver?.GetLogger<TimeUpdater>());
		}

		public TimeUpdater BuildTimeUpdater(
			string id,
			bool togglable = true,
			bool active = true,
			bool scalable = true,
			float scale = 1f,
			bool hasFixedDelta = false,
			float fixedDelta = 0.02f,
			bool canHaveNegativeDelta = false,
			int maxEmissionsPerSync = TimeUpdaterDescriptor.DEFAULT_MAX_EMISSIONS_PER_SYNC,
			EFixedDeltaOverflowPolicy overflowPolicy = EFixedDeltaOverflowPolicy.DiscardRemainder)
		{
			return BuildTimeUpdater(
				new TimeUpdaterDescriptor(
					id,
					togglable,
					active,
					scalable,
					scale,
					hasFixedDelta,
					fixedDelta,
					canHaveNegativeDelta,
					maxEmissionsPerSync,
					overflowPolicy));
		}

		public TickUpdater BuildTickUpdater(
			TickUpdaterDescriptor descriptor)
		{
			var pinger = publisherFactory
				.BuildPinger();

			var accumulator = timerFactory
				.BuildTickTimer(
					ACCUMULATOR_ID);

			accumulator.Accumulate = true;

			return new TickUpdater(
				descriptor,
				pinger,
				subscriptionFactory,
				accumulator,
				loggerResolver?.GetLogger<TickUpdater>());
		}

		public TickUpdater BuildTickUpdater(
			string id,
			bool togglable = true,
			bool active = true)
		{
			return BuildTickUpdater(
				new TickUpdaterDescriptor(
					id,
					togglable,
					active));
		}
	}
}
