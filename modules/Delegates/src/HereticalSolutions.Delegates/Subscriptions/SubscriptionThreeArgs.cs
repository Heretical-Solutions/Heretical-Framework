using System;

using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Concrete three-argument subscription. Created via
	/// <c>ISubscriptionFactory</c>; pool-managed instances are recycled on
	/// cleanup/disposal and must not be used afterwards.
	/// </summary>
	/// <typeparam name="T1">First argument type.</typeparam>
	/// <typeparam name="T2">Second argument type.</typeparam>
	/// <typeparam name="T3">Third argument type.</typeparam>
	public class SubscriptionThreeArgs<T1, T2, T3>
		: SubscriptionBase,
		  ISubscriptionThreeArgs<T1, T2, T3>
	{
		private Action<T1, T2, T3> handler;

		private IPool<SubscriptionThreeArgs<T1, T2, T3>> pool;

		internal SubscriptionThreeArgs(
			Action<T1, T2, T3> handler,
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
			Action<T1, T2, T3> handler,
			IPool<SubscriptionThreeArgs<T1, T2, T3>> pool)
		{
			this.handler = handler;

			this.pool = pool;
		}

		#region ISubscriptionThreeArgs

		/// <inheritdoc/>
		public bool Subscribe(
			ISubscribableThreeArgs<T1, T2, T3> publisher)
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

			return ((ISubscribableThreeArgs<T1, T2, T3>)Publisher).Unsubscribe(this);
		}

		#endregion

		#region IInvokableThreeArgs

		/// <inheritdoc/>
		public void Invoke(
			T1 arg1,
			T2 arg2,
			T3 arg3)
		{
			handler?.Invoke(arg1, arg2, arg3);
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
