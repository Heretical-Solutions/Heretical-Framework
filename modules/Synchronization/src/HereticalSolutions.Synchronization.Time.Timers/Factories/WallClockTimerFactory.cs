using System;
using HereticalSolutions.Delegates;

namespace HereticalSolutions.Synchronization.Time.Timers.Factories
{
	/// <summary>
	/// Builds <see cref="WallClockTimer"/> instances with their full lifecycle event
	/// publishers and a wall-clock time source (system UTC by default).
	/// </summary>
	public class WallClockTimerFactory
	{
		private readonly IPublisherFactory publisherFactory;

		private readonly ISubscriptionFactory subscriptionFactory;

		private readonly IDateTimeProvider defaultDateTimeProvider;

		public WallClockTimerFactory(
			IPublisherFactory publisherFactory,
			ISubscriptionFactory subscriptionFactory,
			IDateTimeProvider defaultDateTimeProvider = null)
		{
			this.publisherFactory = publisherFactory;

			this.subscriptionFactory = subscriptionFactory;

			this.defaultDateTimeProvider = defaultDateTimeProvider
				?? SystemDateTimeProvider.Instance;
		}

		public WallClockTimer BuildWallClockTimer(
			string id = TimerConsts.ANONYMOUS_TIMER_ID,
			TimeSpan defaultDuration = default,
			IDateTimeProvider dateTimeProvider = null)
		{
			return new WallClockTimer(
				id,
				defaultDuration,
				dateTimeProvider ?? defaultDateTimeProvider,
				BuildEventPublisher(),
				BuildEventPublisher(),
				BuildEventPublisher(),
				BuildEventPublisher(),
				BuildEventPublisher(),
				BuildEventPublisher(),
				BuildEventPublisher(),
				subscriptionFactory);
		}

		private IBroadcasterSingleArg<ITimer> BuildEventPublisher()
		{
			return publisherFactory
				.BuildBroadcasterSingleArg<ITimer>();
		}
	}
}
