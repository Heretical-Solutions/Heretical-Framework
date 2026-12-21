using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Messaging
{
	/// <summary>
	/// The currency of sending: a checked-out pooled message plus the
	/// internal plumbing needed to recycle it. Struct — no allocation.
	/// </summary>
	/// <typeparam name="TMessage">Message type.</typeparam>
	/// <remarks>
	/// Obtained from <see cref="IMessageSender.Pop{TMessage}"/>; write the
	/// payload through <see cref="Message"/>; pass back to the bus via
	/// <c>Send</c>/<c>Post</c> exactly once. The instance is recycled after
	/// dispatch — do not retain it, do not send the same lease twice (the
	/// pool's status tracking treats a double push as an error).
	/// </remarks>
	public readonly struct MessageLease<TMessage>
		where TMessage : class
	{
		internal MessageLease(
			TMessage message,
			IPoolLease<object> facade,
			IMessageChannel channel)
		{
			Message = message;

			Facade = facade;

			Channel = channel;
		}

		/// <summary>
		/// The pooled message instance. Write the payload through its
		/// members; never store the reference past <c>Send</c>/delivery.
		/// </summary>
		public TMessage Message { get; }

		/// <summary>
		/// Pool ticket used to recycle the instance. Internal plumbing —
		/// not part of the public surface.
		/// </summary>
		internal IPoolLease<object> Facade { get; }

		/// <summary>
		/// Owning channel (publish path and mailbox routing). Internal
		/// plumbing — not part of the public surface.
		/// </summary>
		internal IMessageChannel Channel { get; }
	}

	/// <summary>
	/// Untyped <see cref="MessageLease{TMessage}"/> for the dynamic
	/// (<see cref="System.Type"/>-based) path. Struct — no allocation.
	/// </summary>
	public readonly struct MessageLease
	{
		internal MessageLease(
			object message,
			IPoolLease<object> facade,
			IMessageChannel channel)
		{
			Message = message;

			Facade = facade;

			Channel = channel;
		}

		/// <summary>
		/// The pooled message instance as <see cref="object"/>.
		/// </summary>
		public object Message { get; }

		/// <summary>
		/// Pool ticket used to recycle the instance. Internal plumbing —
		/// not part of the public surface.
		/// </summary>
		internal IPoolLease<object> Facade { get; }

		/// <summary>
		/// Owning channel (publish path and mailbox routing). Internal
		/// plumbing — not part of the public surface.
		/// </summary>
		internal IMessageChannel Channel { get; }
	}
}
