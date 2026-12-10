using System;

using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Logging;

namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Base class for all concrete subscriptions. Implements the lifecycle
	/// handshake (<see cref="ISubscriptionLifecycle"/>) and the shared state
	/// machine: a subscription is either inactive (no publisher) or active
	/// (attached to exactly one publisher). The constructor is protected so the
	/// async/concurrent implementation satellites, which live in separate
	/// assemblies, can derive from it.
	/// </summary>
	public abstract class SubscriptionBase
		: ISubscription,
		  ISubscriptionLifecycle,
		  ICleanuppable,
		  IDisposable
	{
		protected readonly ILogger logger;

		private ISubscribable publisher;

		protected SubscriptionBase(
			ILogger logger)
		{
			this.logger = logger;

			Active = false;

			publisher = null;
		}

		#region ISubscription

		/// <inheritdoc/>
		public bool Active { get; private set; }

		/// <inheritdoc/>
		public abstract bool Unsubscribe();

		#endregion

		/// <summary>
		/// The publisher this subscription is currently attached to
		/// (null while inactive). Typed per arity in the concrete classes.
		/// </summary>
		protected ISubscribable Publisher => publisher;

		#region ISubscriptionLifecycle

		/// <inheritdoc/>
		bool ISubscriptionLifecycle.ValidateAttachment(
			ISubscribable publisher)
		{
			if (Active)
			{
				logger.LogError(
					GetType(),
					$"ATTEMPT TO ATTACH A SUBSCRIPTION THAT IS ALREADY ACTIVE: {GetHashCode()}");

				return false;
			}

			if (this.publisher != null)
			{
				logger.LogError(
					GetType(),
					$"SUBSCRIPTION ALREADY HAS A PUBLISHER: {GetHashCode()}");

				return false;
			}

			return true;
		}

		/// <inheritdoc/>
		void ISubscriptionLifecycle.Attach(
			ISubscribable publisher)
		{
			this.publisher = publisher;

			Active = true;
		}

		/// <inheritdoc/>
		bool ISubscriptionLifecycle.ValidateDetachment(
			ISubscribable publisher)
		{
			if (!Active)
			{
				logger.LogError(
					GetType(),
					$"ATTEMPT TO DETACH A SUBSCRIPTION THAT IS NOT ACTIVE: {GetHashCode()}");

				return false;
			}

			if (this.publisher != publisher)
			{
				logger.LogError(
					GetType(),
					$"INVALID PUBLISHER: {GetHashCode()}");

				return false;
			}

			return true;
		}

		/// <inheritdoc/>
		void ISubscriptionLifecycle.Detach()
		{
			publisher = null;

			Active = false;
		}

		#endregion

		#region ICleanuppable

		/// <inheritdoc/>
		public virtual void Cleanup()
		{
			if (Active)
			{
				Unsubscribe();
			}
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public virtual void Dispose()
		{
			if (Active)
			{
				Unsubscribe();
			}
		}

		#endregion
	}
}
