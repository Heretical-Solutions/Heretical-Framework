using System;

namespace HereticalSolutions.Messaging
{
	/// <summary>
	/// The publish/post view of the message bus, given to systems that only
	/// produce messages.
	/// </summary>
	/// <remarks>
	/// Messages are plain user classes routed by their closed type. They are
	/// pooled: a popped instance is recycled back to its pool after
	/// <see cref="Send{TMessage}(MessageLease{TMessage})"/> or after mailbox
	/// delivery — <b>handlers must not retain message references</b>.
	///
	/// A lease returned by <see cref="Pop{TMessage}"/> MUST be paired with
	/// exactly one <c>Send</c>/<c>Post</c>; an unpaired pop keeps its pool
	/// element checked out indefinitely. The
	/// <see cref="Send{TMessage}(Action{TMessage})"/> /
	/// <see cref="Post{TMessage}(Action{TMessage})"/> conveniences guarantee
	/// pairing (and recycle the instance even if the write delegate throws).
	///
	/// No-alloc contract: Pop/Send/Post produce no GC allocations after
	/// warm-up. The <c>Action{TMessage}</c> conveniences allocate only if the
	/// passed lambda captures. The untyped (<see cref="Type"/>) overloads are
	/// convenience paths for tooling/serialization and may allocate.
	///
	/// Thread safety: implementations of the core module are single-threaded.
	/// The concurrent variant documents its own threading model.
	/// </remarks>
	public interface IMessageSender
	{
		/// <summary>
		/// Checks out a pooled message instance of the registered type
		/// <typeparamref name="TMessage"/>.
		/// </summary>
		/// <typeparam name="TMessage">Registered message type.</typeparam>
		/// <returns>
		/// A lease carrying the message instance. If a reset delegate was
		/// supplied at registration, it has been applied to the instance.
		/// Must be paired with <c>Send</c>/<c>Post</c>.
		/// </returns>
		/// <exception cref="ArgumentException">
		/// <typeparamref name="TMessage"/> is not registered on this bus.
		/// </exception>
		MessageLease<TMessage> Pop<TMessage>()
			where TMessage : class;

		/// <summary>
		/// Dynamic-path <see cref="Pop{TMessage}"/> by runtime type.
		/// Allocating convenience — not for hot paths.
		/// </summary>
		/// <exception cref="ArgumentException">
		/// <paramref name="messageType"/> is not registered on this bus.
		/// </exception>
		MessageLease Pop(
			Type messageType);

		/// <summary>
		/// Publishes <paramref name="lease"/>'s message to the current
		/// subscribers on the calling thread (Delegates snapshot semantics:
		/// handlers see the subscription set as of publish start; a handler
		/// that throws aborts the publish and the exception propagates to
		/// this caller), then returns the instance to its pool — even if a
		/// handler throws.
		/// </summary>
		void Send<TMessage>(
			MessageLease<TMessage> lease)
			where TMessage : class;

		/// <summary>
		/// Pop → write → Send in one call. The instance is recycled even if
		/// <paramref name="write"/> throws (nothing is published in that
		/// case). A capturing lambda allocates — use static methods or cached
		/// delegates on strict no-alloc paths.
		/// </summary>
		/// <exception cref="ArgumentException">
		/// <typeparamref name="TMessage"/> is not registered on this bus.
		/// </exception>
		void Send<TMessage>(
			Action<TMessage> write)
			where TMessage : class;

		/// <summary>
		/// Untyped <see cref="Send{TMessage}(MessageLease{TMessage})"/> for
		/// the dynamic path.
		/// </summary>
		void Send(
			MessageLease lease);

		/// <summary>
		/// Enqueues the lease's message for later delivery by
		/// <see cref="IMessageBus.DeliverMailbox"/>. The instance stays
		/// checked out of its pool (and owned by the mailbox) until
		/// delivered; handlers must not retain it after delivery.
		/// </summary>
		void Post<TMessage>(
			MessageLease<TMessage> lease)
			where TMessage : class;

		/// <summary>
		/// Pop → write → Post in one call. The instance is recycled even if
		/// <paramref name="write"/> throws (nothing is enqueued in that
		/// case). A capturing lambda allocates — see
		/// <see cref="Send{TMessage}(Action{TMessage})"/>.
		/// </summary>
		/// <exception cref="ArgumentException">
		/// <typeparamref name="TMessage"/> is not registered on this bus.
		/// </exception>
		void Post<TMessage>(
			Action<TMessage> write)
			where TMessage : class;

		/// <summary>
		/// Untyped <see cref="Post{TMessage}(MessageLease{TMessage})"/> for
		/// the dynamic path.
		/// </summary>
		void Post(
			MessageLease lease);
	}
}
