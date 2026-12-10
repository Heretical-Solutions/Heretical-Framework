using System;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Non-generic base for all subscriptions.
	/// </summary>
	/// <remarks>
	/// A subscription can be attached to at most one publisher at a time.
	/// Lifetime is managed by the class that uses the subscription:
	/// <see cref="Unsubscribe"/> detaches it from its publisher, and
	/// <see cref="ICleanuppable.Cleanup"/>/<see cref="IDisposable.Dispose"/>
	/// perform final teardown. Subscriptions handed out by a pooled
	/// subscription factory are recycled on cleanup/disposal and must not be
	/// used afterwards.
	/// </remarks>
	public interface ISubscription
		: ICleanuppable,
		  IDisposable
	{
		/// <summary>
		/// True between a successful subscribe and the matching unsubscribe/termination.
		/// </summary>
		bool Active { get; }

		/// <summary>
		/// Detaches this subscription from its current publisher.
		/// </summary>
		/// <returns>False if the subscription is not active.</returns>
		bool Unsubscribe();
	}
}
