using System;

using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Concrete single-argument subscription. Created via
	/// <c>ISubscriptionFactory</c>; pool-managed instances are recycled on
	/// cleanup/disposal and must not be used afterwards.
	/// </summary>
	/// <typeparam name="T1">Argument type.</typeparam>
	public class SubscriptionSingleArg<T1>
		: SubscriptionBase,
		  ISubscriptionSingleArg<T1>
	{
		private Action<T1> handler;

		private IPool<SubscriptionSingleArg<T1>> pool;

		internal SubscriptionSingleArg(
			Action<T1> handler,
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
			Action<T1> handler,
			IPool<SubscriptionSingleArg<T1>> pool)
		{
			this.handler = handler;

			this.pool = pool;
		}

		#region ISubscriptionSingleArg

		/// <inheritdoc/>
		public bool Subscribe(
			ISubscribableSingleArg<T1> publisher)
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

			return ((ISubscribableSingleArg<T1>)Publisher).Unsubscribe(this);
		}

		#endregion

		#region IInvokableSingleArg

		/// <inheritdoc/>
		public void Invoke(
			T1 arg)
		{
			handler?.Invoke(arg);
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
