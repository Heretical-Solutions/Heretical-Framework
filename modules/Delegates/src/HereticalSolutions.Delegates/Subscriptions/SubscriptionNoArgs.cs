using System;

using HereticalSolutions.Logging;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Concrete parameterless subscription. Created via
	/// <c>ISubscriptionFactory</c>; pool-managed instances are recycled on
	/// cleanup/disposal and must not be used afterwards.
	/// </summary>
	public class SubscriptionNoArgs
		: SubscriptionBase,
		  ISubscriptionNoArgs
	{
		private Action handler;

		private IPool<SubscriptionNoArgs> pool;

		internal SubscriptionNoArgs(
			Action handler,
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
			Action handler,
			IPool<SubscriptionNoArgs> pool)
		{
			this.handler = handler;

			this.pool = pool;
		}

		#region ISubscriptionNoArgs

		/// <inheritdoc/>
		public bool Subscribe(
			ISubscribableNoArgs publisher)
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

			return ((ISubscribableNoArgs)Publisher).Unsubscribe(this);
		}

		#endregion

		#region IInvokableNoArgs

		/// <inheritdoc/>
		public void Invoke()
		{
			handler?.Invoke();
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
