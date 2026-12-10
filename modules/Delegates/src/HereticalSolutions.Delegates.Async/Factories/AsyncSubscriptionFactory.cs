using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;

namespace HereticalSolutions.Delegates.Async.Factories
{
	/// <summary>
	/// Plain async subscription factory: every build produces a new
	/// instance. Instances are not recycled; after cleanup/disposal they are
	/// left for the garbage collector. This is the default factory — use
	/// <see cref="PooledAsyncSubscriptionFactory"/> (explicit opt-in) for
	/// pool-managed subscriptions.
	/// </summary>
	public class AsyncSubscriptionFactory
		: IAsyncSubscriptionFactory
	{
		private readonly ILoggerResolver loggerResolver;

		public AsyncSubscriptionFactory(
			ILoggerResolver loggerResolver)
		{
			this.loggerResolver = loggerResolver;
		}

		#region IAsyncSubscriptionFactory

		/// <inheritdoc/>
		public IAsyncSubscriptionNoArgs BuildAsyncSubscriptionNoArgs(
			Func<AsyncExecutionContext, Task> handler)
		{
			ILogger logger =
				loggerResolver?.GetLogger<AsyncSubscriptionNoArgs>();

			return new AsyncSubscriptionNoArgs(
				handler,
				logger);
		}

		/// <inheritdoc/>
		public IAsyncSubscriptionSingleArg<T1> BuildAsyncSubscriptionSingleArg<T1>(
			Func<T1, AsyncExecutionContext, Task> handler)
		{
			ILogger logger =
				loggerResolver?.GetLogger<AsyncSubscriptionSingleArg<T1>>();

			return new AsyncSubscriptionSingleArg<T1>(
				handler,
				logger);
		}

		/// <inheritdoc/>
		public IAsyncSubscriptionTwoArgs<T1, T2> BuildAsyncSubscriptionTwoArgs<T1, T2>(
			Func<T1, T2, AsyncExecutionContext, Task> handler)
		{
			ILogger logger =
				loggerResolver?.GetLogger<AsyncSubscriptionTwoArgs<T1, T2>>();

			return new AsyncSubscriptionTwoArgs<T1, T2>(
				handler,
				logger);
		}

		/// <inheritdoc/>
		public IAsyncSubscriptionThreeArgs<T1, T2, T3> BuildAsyncSubscriptionThreeArgs<T1, T2, T3>(
			Func<T1, T2, T3, AsyncExecutionContext, Task> handler)
		{
			ILogger logger =
				loggerResolver?.GetLogger<AsyncSubscriptionThreeArgs<T1, T2, T3>>();

			return new AsyncSubscriptionThreeArgs<T1, T2, T3>(
				handler,
				logger);
		}

		#endregion
	}
}
