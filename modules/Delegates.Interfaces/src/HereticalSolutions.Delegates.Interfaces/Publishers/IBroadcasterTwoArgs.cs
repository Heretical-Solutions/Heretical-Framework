using System;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Full two-argument publisher: event invoker
	/// (<see cref="IPublisherTwoArgs{T1,T2}"/>) and subscription provider
	/// (<see cref="ISubscribableTwoArgs{T1,T2}"/>) in one object.
	/// </summary>
	/// <typeparam name="T1">First argument type.</typeparam>
	/// <typeparam name="T2">Second argument type.</typeparam>
	/// <remarks>
	/// Lifetime is managed by the class that uses the broadcaster: call
	/// <see cref="ICleanuppable.Cleanup"/> or <see cref="IDisposable.Dispose"/>
	/// to detach all subscriptions and release internal pooled resources.
	/// Instances are created via <c>IPublisherFactory</c>.
	/// </remarks>
	public interface IBroadcasterTwoArgs<T1, T2>
		: IPublisherTwoArgs<T1, T2>,
		  ISubscribableTwoArgs<T1, T2>,
		  ICleanuppable,
		  IDisposable
	{
	}
}
