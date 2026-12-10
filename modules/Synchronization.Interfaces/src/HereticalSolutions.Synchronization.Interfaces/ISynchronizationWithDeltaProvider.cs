namespace HereticalSolutions.Synchronization
{
	/// <summary>
	/// Drives <see cref="ISynchronizableWithDelta{TDelta}"/> subscribers with
	/// synchronization pulses carrying a delta value.
	/// </summary>
	/// <remarks>
	/// Subscribers must also implement <see cref="ISynchronizationSubscriber"/> so the
	/// provider can hook their reusable subscription into its publisher.
	/// </remarks>
	/// <typeparam name="TDelta">The type of the delta value.</typeparam>
	public interface ISynchronizationWithDeltaProvider<TDelta>
	{
		void Subscribe(
			ISynchronizableWithDelta<TDelta> synchronizable);

		void Unsubscribe(
			ISynchronizableWithDelta<TDelta> synchronizable);

		void UnsubscribeAll();
	}
}
