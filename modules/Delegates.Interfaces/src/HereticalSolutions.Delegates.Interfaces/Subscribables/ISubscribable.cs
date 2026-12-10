namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Non-generic base for all subscribables (publisher as a subscription provider).
	/// </summary>
	public interface ISubscribable
	{
		/// <summary>
		/// Amount of currently attached subscriptions.
		/// </summary>
		int SubscriptionCount { get; }

		/// <summary>
		/// Detaches all currently attached subscriptions.
		/// </summary>
		void UnsubscribeAll();
	}
}
