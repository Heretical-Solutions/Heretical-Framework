using System;

using HereticalSolutions.Delegates;
using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Messaging
{
	/// <summary>
	/// Non-generic internal contract of a per-message-type channel
	/// (message pool + broadcaster). Lets the bus core and the mailbox stay
	/// type-agnostic; typed access goes through
	/// <see cref="IMessageChannel{TMessage}"/>.
	/// Internal plumbing — not part of the public surface.
	/// </summary>
	internal interface IMessageChannel
	{
		/// <summary>
		/// The closed message type this channel routes.
		/// </summary>
		Type MessageType { get; }

		/// <summary>
		/// Pops a facade from the channel's pool and applies the
		/// registration-time reset delegate (if any) to its value.
		/// </summary>
		IPoolLease<object> PopFacade();

		/// <summary>
		/// Publishes the facade's value to the channel's subscribers, then
		/// returns the facade to its pool — even if a handler throws.
		/// </summary>
		void Deliver(
			IPoolLease<object> facade);

		/// <summary>
		/// Returns the facade to the channel's pool WITHOUT publishing.
		/// Goes through the channel's pool reference (not
		/// <see cref="IPoolLease{T}.Push"/>), so a concurrent pool's
		/// synchronization lock is honored.
		/// </summary>
		void RecycleFacade(
			IPoolLease<object> facade);

		/// <summary>
		/// Dynamic-path subscribe: wraps <paramref name="handler"/> (must be
		/// an <c>Action</c> of the channel's exact message type) into a
		/// subscription and attaches it.
		/// </summary>
		/// <returns>
		/// False if the delegate has the wrong signature or the attach
		/// failed.
		/// </returns>
		bool Subscribe(
			Delegate handler,
			out ISubscription subscription);

		/// <summary>
		/// Detaches all subscriptions and cleans pooled resources. The
		/// channel remains usable.
		/// </summary>
		void CleanupChannel();

		/// <summary>
		/// Final teardown. The channel must not be used afterwards.
		/// </summary>
		void DisposeChannel();
	}

	/// <summary>
	/// Typed internal contract of a per-message-type channel.
	/// Internal plumbing — not part of the public surface.
	/// </summary>
	/// <typeparam name="TMessage">Message type.</typeparam>
	internal interface IMessageChannel<TMessage>
		: IMessageChannel
		where TMessage : class
	{
		/// <summary>
		/// Attaches a Delegates subscription to the channel's broadcaster.
		/// </summary>
		bool SubscribeTyped(
			ISubscriptionSingleArg<TMessage> subscription);

		/// <summary>
		/// Detaches a Delegates subscription from the channel's
		/// broadcaster.
		/// </summary>
		bool UnsubscribeTyped(
			ISubscriptionSingleArg<TMessage> subscription);
	}
}
