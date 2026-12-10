using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Concrete async parameterless subscription. Created via
	/// <c>IAsyncSubscriptionFactory</c>; pool-managed instances are recycled
	/// on cleanup/disposal and must not be used afterwards.
	/// </summary>
	public class AsyncSubscriptionNoArgs
		: SubscriptionBase,
		  IAsyncSubscriptionNoArgs
	{
		private Func<AsyncExecutionContext, Task> handler;

		private IPool<AsyncSubscriptionNoArgs> pool;

		internal AsyncSubscriptionNoArgs(
			Func<AsyncExecutionContext, Task> handler,
			ILogger logger)
			: base(logger)
		{
			this.handler = handler;

			pool = null;
		}

		/// <summary>
		/// (Re)binds this instance to a handler and a pool. Called by the
		/// pooled subscription factory on every pool pop.
		/// </summary>
		internal void Initialize(
			Func<AsyncExecutionContext, Task> handler,
			IPool<AsyncSubscriptionNoArgs> pool)
		{
			this.handler = handler;

			this.pool = pool;
		}

		#region IAsyncSubscriptionNoArgs

		/// <inheritdoc/>
		public bool Subscribe(
			IAsyncSubscribableNoArgs publisher)
		{
			if (Active)
			{
				logger.LogError(
					GetType(),
					$"ATTEMPT TO SUBSCRIBE A SUBSCRIPTION THAT IS ALREADY ACTIVE: {GetHashCode()}");

				return false;
			}

			return publisher.Subscribe(this);
		}

		/// <inheritdoc/>
		public override bool Unsubscribe()
		{
			if (!Active)
			{
				return false;
			}

			return ((IAsyncSubscribableNoArgs)Publisher).Unsubscribe(this);
		}

		#endregion

		#region IAsyncInvokableNoArgs

		/// <inheritdoc/>
		public Task InvokeAsync(
			AsyncExecutionContext asyncContext)
		{
			return handler?.Invoke(asyncContext) ?? Task.CompletedTask;
		}

		#endregion

		#region ICleanuppable

		/// <inheritdoc/>
		public override void Cleanup()
		{
			base.Cleanup();

			ReturnToPool();
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public override void Dispose()
		{
			base.Dispose();

			ReturnToPool();
		}

		#endregion

		private void ReturnToPool()
		{
			var currentPool = pool;

			if (currentPool == null)
			{
				return;
			}

			pool = null;

			handler = null;

			currentPool.Push(this);
		}
	}
}
