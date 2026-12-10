using System;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Full async three-argument publisher: event invoker
	/// (<see cref="IAsyncPublisherThreeArgs{T1,T2,T3}"/>) and subscription
	/// provider (<see cref="IAsyncSubscribableThreeArgs{T1,T2,T3}"/>) in one
	/// object.
	/// </summary>
	/// <typeparam name="T1">First argument type.</typeparam>
	/// <typeparam name="T2">Second argument type.</typeparam>
	/// <typeparam name="T3">Third argument type.</typeparam>
	public interface IAsyncBroadcasterThreeArgs<T1, T2, T3>
		: IAsyncPublisherThreeArgs<T1, T2, T3>,
		  IAsyncSubscribableThreeArgs<T1, T2, T3>,
		  ICleanuppable,
		  IDisposable
	{
	}
}
