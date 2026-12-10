using System;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Full single-argument publisher: event invoker
	/// (<see cref="IPublisherSingleArg{T1}"/>) and subscription provider
	/// (<see cref="ISubscribableSingleArg{T1}"/>) in one object.
	/// </summary>
	/// <typeparam name="T1">Argument type.</typeparam>
	/// <remarks>
	/// Lifetime is managed by the class that uses the broadcaster: call
	/// <see cref="ICleanuppable.Cleanup"/> or <see cref="IDisposable.Dispose"/>
	/// to detach all subscriptions and release internal pooled resources.
	/// Instances are created via <c>IPublisherFactory</c>.
	/// </remarks>
	public interface IBroadcasterSingleArg<T1>
		: IPublisherSingleArg<T1>,
		  ISubscribableSingleArg<T1>,
		  ICleanuppable,
		  IDisposable
	{
	}
}
