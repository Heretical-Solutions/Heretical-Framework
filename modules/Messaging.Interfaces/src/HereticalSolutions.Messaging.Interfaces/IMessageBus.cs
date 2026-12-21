using System;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Messaging
{
	/// <summary>
	/// The owner view of the message bus: message-type registration, mailbox
	/// pumping and lifecycle, in addition to the sender and subscribable
	/// views.
	/// </summary>
	/// <remarks>
	/// Registration is a setup-phase operation: register message types after
	/// building the bus, before use (the concurrent variant relaxes this —
	/// see its own documentation). Registering the same type twice throws;
	/// unregistering a type that still has checked-out leases or pending
	/// mailbox entries is misuse and undefined beyond best-effort disposal.
	/// </remarks>
	public interface IMessageBus
		: IMessageSender,
		  IMessageSubscribable,
		  ICleanuppable,
		  IDisposable
	{
		/// <summary>
		/// Creates the channel for <typeparamref name="TMessage"/>: a pooled
		/// message supply (initial/additional amounts per
		/// <paramref name="configuration"/>) and a Delegates broadcaster.
		/// </summary>
		/// <remarks>
		/// <typeparamref name="TMessage"/> must have a parameterless
		/// constructor (pooled instances are activator-allocated).
		/// </remarks>
		/// <typeparam name="TMessage">Message type to register.</typeparam>
		/// <param name="configuration">
		/// Pool sizing. <c>default</c> is normalized to
		/// <see cref="MessagePoolConfiguration.Default"/> (8 initial / 8
		/// additional).
		/// </param>
		/// <param name="resetDelegate">
		/// Optional reset applied to every instance when it is popped, so a
		/// leased message always starts clean. Registered once — allocation
		/// at registration time only.
		/// </param>
		/// <exception cref="ArgumentException">
		/// <typeparamref name="TMessage"/> is already registered.
		/// </exception>
		void RegisterMessageType<TMessage>(
			MessagePoolConfiguration configuration = default,
			Action<TMessage> resetDelegate = null)
			where TMessage : class;

		/// <summary>
		/// Disposes the type's channel (pool + broadcaster). False if the
		/// type is not registered. Unregistering with checked-out leases or
		/// pending mailbox entries is misuse (see remarks).
		/// </summary>
		bool UnregisterMessageType<TMessage>()
			where TMessage : class;

		/// <summary>
		/// True if <typeparamref name="TMessage"/> has a channel on this bus.
		/// </summary>
		bool IsRegistered<TMessage>()
			where TMessage : class;

		/// <summary>
		/// Mailbox entries awaiting delivery.
		/// </summary>
		int PendingCount { get; }

		/// <summary>
		/// Delivers queued messages on the calling thread, oldest first, and
		/// returns the number delivered. Snapshot semantics: the count is
		/// taken at entry, so messages posted during delivery (e.g. from a
		/// handler) wait for the next call. If a handler throws, the
		/// exception propagates, the current message is still recycled, and
		/// the remaining entries stay queued for the next call.
		/// </summary>
		int DeliverMailbox();

		/// <summary>
		/// Recycles every queued mailbox entry back to its pool, detaches all
		/// subscriptions on all channels and cleans pooled resources. The bus
		/// remains usable (registrations are kept). Leases checked out at
		/// this moment are the user's responsibility.
		/// </summary>
		new void Cleanup();

		/// <summary>
		/// <see cref="Cleanup"/> plus disposal of owned channels. The bus
		/// must not be used afterwards.
		/// </summary>
		new void Dispose();
	}
}
