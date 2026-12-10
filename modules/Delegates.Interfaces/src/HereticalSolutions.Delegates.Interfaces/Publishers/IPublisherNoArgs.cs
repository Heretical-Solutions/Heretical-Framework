namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Publisher that publishes events without arguments.
	/// </summary>
	/// <remarks>
	/// Publishing iterates over a snapshot copy of the current subscription set.
	/// Subscriptions added during the ongoing publish are invoked from the next
	/// publish on; subscriptions removed during the ongoing publish are skipped
	/// if their turn has not come yet. Exceptions thrown by handlers propagate
	/// to the caller and abort the ongoing publish (remaining handlers are
	/// skipped); the snapshot copy is returned to the pool regardless.
	/// </remarks>
	public interface IPublisherNoArgs
	{
		/// <summary>
		/// Publishes an event to all active subscribers.
		/// </summary>
		void Publish();
	}
}
