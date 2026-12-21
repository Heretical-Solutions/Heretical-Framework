using System;

using HereticalSolutions.Delegates;

namespace HereticalSolutions.Messaging
{
	/// <summary>
	/// The subscription view of the message bus, given to systems that
	/// consume messages.
	/// </summary>
	/// <remarks>
	/// Subscriptions are Delegates subscriptions and their lifetime is
	/// managed by the class that uses them (the Delegates ownership model):
	/// unsubscribe via <see cref="ISubscription.Unsubscribe"/> (or the
	/// bus-side overload below), final teardown via the subscription's
	/// <c>Cleanup()</c>/<c>Dispose()</c>. If the bus was built with a pooled
	/// subscription factory, cleaned-up subscriptions are recycled and must
	/// not be reused.
	///
	/// Handlers run on the publishing thread, synchronous with
	/// <see cref="IMessageSender.Send{TMessage}(MessageLease{TMessage})"/>
	/// or with the mailbox delivery. Messages are recycled after dispatch —
	/// copy out what you need, never retain the reference.
	/// </remarks>
	public interface IMessageSubscribable
	{
		/// <summary>
		/// Builds a subscription wrapping <paramref name="handler"/> via the
		/// bus's injected subscription factory (plain by default; pooled if
		/// configured so) and attaches it to the
		/// <typeparamref name="TMessage"/> channel.
		/// </summary>
		/// <typeparam name="TMessage">Registered message type.</typeparam>
		/// <param name="handler">Handler invoked per message.</param>
		/// <returns>
		/// The attached subscription. Lifetime is user-managed.
		/// </returns>
		/// <exception cref="ArgumentException">
		/// <typeparamref name="TMessage"/> is not registered on this bus.
		/// </exception>
		ISubscriptionSingleArg<TMessage> Subscribe<TMessage>(
			Action<TMessage> handler)
			where TMessage : class;

		/// <summary>
		/// Attaches an explicit Delegates subscription (built by the user
		/// via any <c>ISubscriptionFactory</c>).
		/// </summary>
		/// <returns>
		/// False (with an optional error log) if the subscription is already
		/// active, still attached to another publisher, or
		/// <typeparamref name="TMessage"/> is not registered — no throwing;
		/// the same false-return handshake as Delegates subscriptions.
		/// </returns>
		bool Subscribe<TMessage>(
			ISubscriptionSingleArg<TMessage> subscription)
			where TMessage : class;

		/// <summary>
		/// Dynamic-path subscribe by runtime type. The delegate must be an
		/// <c>Action{TMessage}</c> of the exact message type. Allocating
		/// convenience — not for hot paths.
		/// </summary>
		/// <returns>
		/// The attached subscription, or null (with an optional error log)
		/// if the type is not registered or the delegate has the wrong
		/// signature.
		/// </returns>
		ISubscription Subscribe(
			Type messageType,
			Delegate handler);

		/// <summary>
		/// Detaches the subscription. (<see cref="ISubscription.Unsubscribe"/>
		/// remains the primary way; this overload exists for API symmetry.)
		/// </summary>
		/// <returns>
		/// False if the subscription is not active, is attached to another
		/// bus, or <typeparamref name="TMessage"/> is not registered.
		/// </returns>
		bool Unsubscribe<TMessage>(
			ISubscriptionSingleArg<TMessage> subscription)
			where TMessage : class;
	}
}
