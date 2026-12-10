using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Concrete async three-argument subscription. Created via
	/// <c>IAsyncSubscriptionFactory</c>; pool-managed instances are recycled
	/// on cleanup/disposal and must not be used afterwards.
	/// </summary>
	/// <typeparam name="T1">First argument type.</typeparam>
	/// <typeparam name="T2">Second argument type.</typeparam>
	/// <typeparam name="T3">Third argument type.</typeparam>
	public class AsyncSubscriptionThreeArgs<T1, T2, T3>
		: SubscriptionBase,
		  IAsyncSubscriptionThreeArgs<T1, T2, T3>
	{
		private Func<T1, T2, T3, AsyncExecutionContext, Task> handler;

		private IPool<AsyncSubscriptionThreeArgs<T1, T2, T3>> pool;

		internal AsyncSubscriptionThreeArgs(
			Func<T1, T2, T3, AsyncExecutionContext, Task> handler,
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
			Func<T1, T2, T3, AsyncExecutionContext, Task> handler,
			IPool<AsyncSubscriptionThreeArgs<T1, T2, T3>> pool)
		{
			this.handler = handler;

			this.pool = pool;
		}

		#region IAsyncSubscriptionThreeArgs

		/// <inheritdoc/>
		public bool Subscribe(
			IAsyncSubscribableThreeArgs<T1, T2, T3> publisher)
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

			return ((IAsyncSubscribableThreeArgs<T1, T2, T3>)Publisher).Unsubscribe(this);
		}

		#endregion

		#region IAsyncInvokableThreeArgs

		/// <inheritdoc/>
		public Task InvokeAsync(
			T1 arg1,
			T2 arg2,
			T3 arg3,
			AsyncExecutionContext asyncContext)
		{
			return handler?.Invoke(arg1, arg2, arg3, asyncContext) ?? Task.CompletedTask;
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
