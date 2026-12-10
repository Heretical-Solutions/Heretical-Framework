using System;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Delegates.Concurrent.Factories
{
	/// <summary>
	/// Plain thread-safe subscription factory: every build produces a new
	/// instance. Implements the base <see cref="ISubscriptionFactory"/> —
	/// concurrency is an implementation detail behind the interface.
	/// </summary>
	public class ConcurrentSubscriptionFactory
		: ISubscriptionFactory
	{
		private readonly ILoggerResolver loggerResolver;

		public ConcurrentSubscriptionFactory(
			ILoggerResolver loggerResolver)
		{
			this.loggerResolver = loggerResolver;
		}

		#region ISubscriptionFactory

		/// <inheritdoc/>
		public ISubscriptionNoArgs BuildSubscriptionNoArgs(
			Action handler)
		{
			ILogger logger =
				loggerResolver?.GetLogger<ConcurrentSubscriptionNoArgs>();

			return new ConcurrentSubscriptionNoArgs(
				handler,
				logger);
		}

		/// <inheritdoc/>
		public ISubscriptionSingleArg<T1> BuildSubscriptionSingleArg<T1>(
			Action<T1> handler)
		{
			ILogger logger =
				loggerResolver?.GetLogger<ConcurrentSubscriptionSingleArg<T1>>();

			return new ConcurrentSubscriptionSingleArg<T1>(
				handler,
				logger);
		}

		/// <inheritdoc/>
		public ISubscriptionTwoArgs<T1, T2> BuildSubscriptionTwoArgs<T1, T2>(
			Action<T1, T2> handler)
		{
			ILogger logger =
				loggerResolver?.GetLogger<ConcurrentSubscriptionTwoArgs<T1, T2>>();

			return new ConcurrentSubscriptionTwoArgs<T1, T2>(
				handler,
				logger);
		}

		/// <inheritdoc/>
		public ISubscriptionThreeArgs<T1, T2, T3> BuildSubscriptionThreeArgs<T1, T2, T3>(
			Action<T1, T2, T3> handler)
		{
			ILogger logger =
				loggerResolver?.GetLogger<ConcurrentSubscriptionThreeArgs<T1, T2, T3>>();

			return new ConcurrentSubscriptionThreeArgs<T1, T2, T3>(
				handler,
				logger);
		}

		#endregion
	}
}
