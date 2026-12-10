using System;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Full three-argument publisher: event invoker
	/// (<see cref="IPublisherThreeArgs{T1,T2,T3}"/>) and subscription provider
	/// (<see cref="ISubscribableThreeArgs{T1,T2,T3}"/>) in one object.
	/// </summary>
	/// <typeparam name="T1">First argument type.</typeparam>
	/// <typeparam name="T2">Second argument type.</typeparam>
	/// <typeparam name="T3">Third argument type.</typeparam>
	/// <remarks>
	/// Lifetime is managed by the class that uses the broadcaster: call
	/// <see cref="ICleanuppable.Cleanup"/> or <see cref="IDisposable.Dispose"/>
	/// to detach all subscriptions and release internal pooled resources.
	/// Instances are created via <c>IPublisherFactory</c>.
	/// </remarks>
	public interface IBroadcasterThreeArgs<T1, T2, T3>
		: IPublisherThreeArgs<T1, T2, T3>,
		  ISubscribableThreeArgs<T1, T2, T3>,
		  ICleanuppable,
		  IDisposable
	{
	}
}
