namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Publisher that publishes events with three strongly-typed arguments.
	/// </summary>
	/// <typeparam name="T1">First argument type. Contravariant.</typeparam>
	/// <typeparam name="T2">Second argument type. Contravariant.</typeparam>
	/// <typeparam name="T3">Third argument type. Contravariant.</typeparam>
	/// <remarks>
	/// Publishing iterates over a snapshot copy of the current subscription set.
	/// Subscriptions added during the ongoing publish are invoked from the next
	/// publish on; subscriptions removed during the ongoing publish are skipped
	/// if their turn has not come yet. Exceptions thrown by handlers propagate
	/// to the caller and abort the ongoing publish (remaining handlers are
	/// skipped); the snapshot copy is returned to the pool regardless.
	/// </remarks>
	public interface IPublisherThreeArgs<in T1, in T2, in T3>
	{
		/// <summary>
		/// Publishes an event with the given arguments to all active subscribers.
		/// </summary>
		/// <param name="arg1">First argument passed to every subscriber's handler.</param>
		/// <param name="arg2">Second argument passed to every subscriber's handler.</param>
		/// <param name="arg3">Third argument passed to every subscriber's handler.</param>
		void Publish(
			T1 arg1,
			T2 arg2,
			T3 arg3);
	}
}
