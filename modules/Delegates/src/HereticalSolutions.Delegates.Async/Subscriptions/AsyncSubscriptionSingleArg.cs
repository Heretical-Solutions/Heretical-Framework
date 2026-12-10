using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Concrete async single-argument subscription. Created via
	/// <c>IAsyncSubscriptionFactory</c>; pool-managed instances are recycled
	/// on cleanup/disposal and must not be used afterwards.
	/// </summary>
	/// <typeparam name="T1">Argument type.</typeparam>
	public class AsyncSubscriptionSingleArg<T1>
		: SubscriptionBase,
		  IAsyncSubscriptionSingleArg<T1>
	{
		private Func<T1, AsyncExecutionContext, Task> handler;

		private IPool<AsyncSubscriptionSingleArg<T1>> pool;

		internal AsyncSubscriptionSingleArg(
			Func<T1, AsyncExecutionContext, Task> handler,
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
			Func<T1, AsyncExecutionContext, Task> handler,
			IPool<AsyncSubscriptionSingleArg<T1>> pool)
		{
			this.handler = handler;

			this.pool = pool;
		}

		#region IAsyncSubscriptionSingleArg

		/// <inheritdoc/>
		public bool Subscribe(
			IAsyncSubscribableSingleArg<T1> publisher)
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

			return ((IAsyncSubscribableSingleArg<T1>)Publisher).Unsubscribe(this);
		}

		#endregion

		#region IAsyncInvokableSingleArg

		/// <inheritdoc/>
		public Task InvokeAsync(
			T1 arg,
			AsyncExecutionContext asyncContext)
		{
			return handler?.Invoke(arg, asyncContext) ?? Task.CompletedTask;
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
