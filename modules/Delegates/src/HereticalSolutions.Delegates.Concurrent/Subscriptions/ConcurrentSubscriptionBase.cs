using System;

using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Logging;

namespace HereticalSolutions.Delegates.Concurrent
{
	/// <summary>
	/// Base class for all concurrent subscriptions. The subscription lock
	/// guards <see cref="Active"/> and the publisher back-reference. All
	/// lifecycle operations take the subscription lock first and the
	/// publisher lock second (strict ordering: subscription → publisher),
	/// which keeps the module deadlock-free.
	/// </summary>
	public abstract class ConcurrentSubscriptionBase
		: ISubscription,
		  ISubscriptionLifecycle,
		  ICleanuppable,
		  IDisposable
	{
		protected readonly ILogger logger;

		private readonly object lockObject;

		private bool active;

		private ISubscribable publisher;

		internal ConcurrentSubscriptionBase(
			ILogger logger)
		{
			this.logger = logger;

			lockObject = new object();

			active = false;

			publisher = null;
		}

		/// <summary>
		/// The subscription lock. Take it first; the publisher lock may only
		/// be taken while holding this one.
		/// </summary>
		protected object LockObject => lockObject;

		/// <summary>
		/// The publisher this subscription is currently attached to.
		/// Read only while holding <see cref="LockObject"/>.
		/// </summary>
		protected ISubscribable Publisher => publisher;

		/// <summary>
		/// <see cref="Active"/> for callers already holding
		/// <see cref="LockObject"/>.
		/// </summary>
		protected bool ActiveLocked => active;

		#region ISubscription

		/// <inheritdoc/>
		public bool Active
		{
			get
			{
				lock (lockObject)
				{
					return active;
				}
			}
		}

		/// <inheritdoc/>
		public abstract bool Unsubscribe();

		#endregion

		#region Internal lifecycle (caller holds the subscription lock)

		internal bool ValidateAttachmentLocked(
			ISubscribable publisher)
		{
			if (active)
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

		internal void AttachLocked(
			ISubscribable publisher)
		{
			this.publisher = publisher;

			active = true;
		}

		internal bool ValidateDetachmentLocked(
			ISubscribable publisher)
		{
			if (!active)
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

		internal void DetachLocked()
		{
			publisher = null;

			active = false;
		}

		#endregion

		#region ISubscriptionLifecycle (foreign-publisher path; locks internally)

		/// <inheritdoc/>
		bool ISubscriptionLifecycle.ValidateAttachment(
			ISubscribable publisher)
		{
			lock (lockObject)
			{
				return ValidateAttachmentLocked(publisher);
			}
		}

		/// <inheritdoc/>
		void ISubscriptionLifecycle.Attach(
			ISubscribable publisher)
		{
			lock (lockObject)
			{
				AttachLocked(publisher);
			}
		}

		/// <inheritdoc/>
		bool ISubscriptionLifecycle.ValidateDetachment(
			ISubscribable publisher)
		{
			lock (lockObject)
			{
				return ValidateDetachmentLocked(publisher);
			}
		}

		/// <inheritdoc/>
		void ISubscriptionLifecycle.Detach()
		{
			lock (lockObject)
			{
				DetachLocked();
			}
		}

		#endregion

		#region ICleanuppable

		/// <inheritdoc/>
		public virtual void Cleanup()
		{
			lock (lockObject)
			{
				if (active)
				{
					Unsubscribe();
				}
			}
		}

		#endregion

		#region IDisposable

		/// <inheritdoc/>
		public virtual void Dispose()
		{
			lock (lockObject)
			{
				if (active)
				{
					Unsubscribe();
				}
			}
		}

		#endregion
	}
}
