using System;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Delegates.Factories
{
	/// <summary>
	/// Plain subscription factory: every build produces a new instance.
	/// Instances are not recycled; after cleanup/disposal they are left for
	/// the garbage collector. This is the default factory — use
	/// <see cref="PooledSubscriptionFactory"/> (explicit opt-in) for
	/// pool-managed subscriptions.
	/// </summary>
	public class SubscriptionFactory
		: ISubscriptionFactory
	{
		private readonly ILoggerResolver loggerResolver;

		public SubscriptionFactory(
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
				loggerResolver?.GetLogger<SubscriptionNoArgs>();

			return new SubscriptionNoArgs(
				handler,
				logger);
		}

		/// <inheritdoc/>
		public ISubscriptionSingleArg<T1> BuildSubscriptionSingleArg<T1>(
			Action<T1> handler)
		{
			ILogger logger =
				loggerResolver?.GetLogger<SubscriptionSingleArg<T1>>();

			return new SubscriptionSingleArg<T1>(
				handler,
				logger);
		}

		/// <inheritdoc/>
		public ISubscriptionTwoArgs<T1, T2> BuildSubscriptionTwoArgs<T1, T2>(
			Action<T1, T2> handler)
		{
			ILogger logger =
				loggerResolver?.GetLogger<SubscriptionTwoArgs<T1, T2>>();

			return new SubscriptionTwoArgs<T1, T2>(
				handler,
				logger);
		}

		/// <inheritdoc/>
		public ISubscriptionThreeArgs<T1, T2, T3> BuildSubscriptionThreeArgs<T1, T2, T3>(
			Action<T1, T2, T3> handler)
		{
			ILogger logger =
				loggerResolver?.GetLogger<SubscriptionThreeArgs<T1, T2, T3>>();

			return new SubscriptionThreeArgs<T1, T2, T3>(
				handler,
				logger);
		}

		#endregion
	}
}
