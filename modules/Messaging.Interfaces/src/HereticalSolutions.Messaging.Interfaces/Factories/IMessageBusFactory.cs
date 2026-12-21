namespace HereticalSolutions.Messaging
{
	/// <summary>
	/// Factory for message buses.
	/// </summary>
	/// <remarks>
	/// The returned bus has no registered message types yet — register them
	/// via <see cref="IMessageBus.RegisterMessageType{TMessage}"/> before
	/// use. Buses produced by this factory allocate only at construction and
	/// registration; steady-state send/post/deliver produces no GC
	/// allocations after warm-up.
	/// </remarks>
	public interface IMessageBusFactory
	{
		/// <summary>
		/// Builds an empty message bus.
		/// </summary>
		IMessageBus BuildMessageBus();
	}
}
