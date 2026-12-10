namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Lifecycle handshake between concrete publishers and concrete
	/// subscriptions. User code programs against <see cref="ISubscription"/>
	/// and the subscribable interfaces; this interface only needs to be public
	/// because the async/concurrent implementation satellites live in separate
	/// assemblies and must drive the same handshake.
	/// </summary>
	public interface ISubscriptionLifecycle
	{
		/// <summary>
		/// Validates that this subscription can be attached to the given publisher.
		/// </summary>
		bool ValidateAttachment(
			ISubscribable publisher);

		/// <summary>
		/// Marks this subscription as attached to the given publisher.
		/// </summary>
		void Attach(
			ISubscribable publisher);

		/// <summary>
		/// Validates that this subscription can be detached from the given publisher.
		/// </summary>
		bool ValidateDetachment(
			ISubscribable publisher);

		/// <summary>
		/// Marks this subscription as detached from any publisher.
		/// </summary>
		void Detach();
	}
}
