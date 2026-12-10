namespace HereticalSolutions.Synchronization
{
	/// <summary>
	/// Drives <see cref="ISynchronizable"/> subscribers with synchronization pulses.
	/// </summary>
	/// <remarks>
	/// Subscribers must also implement <see cref="ISynchronizationSubscriber"/> so the
	/// provider can hook their reusable subscription into its publisher.
	/// </remarks>
	public interface ISynchronizationProvider
	{
		void Subscribe(
			ISynchronizable synchronizable);

		void Unsubscribe(
			ISynchronizable synchronizable);

		void UnsubscribeAll();
	}
}
