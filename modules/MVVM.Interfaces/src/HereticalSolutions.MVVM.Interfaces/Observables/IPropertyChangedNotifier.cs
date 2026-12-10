using System;

namespace HereticalSolutions.MVVM
{
	/// <summary>
	/// Notifies subscribers about a value change.
	/// Subscription is method-based: a subscriber can never overwrite other
	/// subscribers by assignment.
	/// </summary>
	/// <typeparam name="T">The type of the observed value.</typeparam>
	public interface IPropertyChangedNotifier<T>
	{
		/// <summary>
		/// Subscribes a handler to value change notifications.
		/// Subscribing the same handler twice results in a single subscription.
		/// </summary>
		void Subscribe(
			Action<T> handler);

		/// <summary>
		/// Removes a previously subscribed handler.
		/// Removing a handler that is not subscribed is a no-op.
		/// </summary>
		void Unsubscribe(
			Action<T> handler);

		/// <summary>
		/// Removes all subscribers.
		/// </summary>
		void UnsubscribeAll();
	}
}
