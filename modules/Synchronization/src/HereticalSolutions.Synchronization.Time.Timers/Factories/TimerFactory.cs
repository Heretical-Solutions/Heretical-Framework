using HereticalSolutions.Delegates;

namespace HereticalSolutions.Synchronization.Time.Timers.Factories
{
	/// <summary>
	/// Builds <see cref="FloatTimer"/> and <see cref="TickTimer"/> instances with
	/// their full lifecycle event publishers.
	/// </summary>
	public class TimerFactory
	{
		private readonly IPublisherFactory publisherFactory;

		private readonly ISubscriptionFactory subscriptionFactory;

		public TimerFactory(
			IPublisherFactory publisherFactory,
			ISubscriptionFactory subscriptionFactory)
		{
			this.publisherFactory = publisherFactory;

			this.subscriptionFactory = subscriptionFactory;
		}

		public FloatTimer BuildFloatTimer(
			string id = TimerConsts.ANONYMOUS_TIMER_ID,
			float defaultDuration = 0f)
		{
			return new FloatTimer(
				id,
				defaultDuration,
				BuildEventPublisher(),
				BuildEventPublisher(),
				BuildEventPublisher(),
				BuildEventPublisher(),
				BuildEventPublisher(),
				BuildEventPublisher(),
				BuildEventPublisher(),
				subscriptionFactory);
		}

		public TickTimer BuildTickTimer(
			string id = TimerConsts.ANONYMOUS_TIMER_ID,
			uint defaultDuration = 0u)
		{
			return new TickTimer(
				id,
				defaultDuration,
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
