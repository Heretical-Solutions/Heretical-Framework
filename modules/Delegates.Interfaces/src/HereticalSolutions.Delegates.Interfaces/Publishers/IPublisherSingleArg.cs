namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Publisher that publishes events with a single strongly-typed argument.
	/// </summary>
	/// <typeparam name="T1">Argument type. Contravariant.</typeparam>
	/// <remarks>
	/// Publishing iterates over a snapshot copy of the current subscription set.
	/// Subscriptions added during the ongoing publish are invoked from the next
	/// publish on; subscriptions removed during the ongoing publish are skipped
	/// if their turn has not come yet. Exceptions thrown by handlers propagate
	/// to the caller and abort the ongoing publish (remaining handlers are
	/// skipped); the snapshot copy is returned to the pool regardless.
	/// </remarks>
	public interface IPublisherSingleArg<in T1>
	{
		/// <summary>
		/// Publishes an event with the given argument to all active subscribers.
		/// </summary>
		/// <param name="arg">Argument passed to every subscriber's handler.</param>
		void Publish(
			T1 arg);
	}
}
