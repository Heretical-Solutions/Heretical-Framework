using System;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Full async two-argument publisher: event invoker
	/// (<see cref="IAsyncPublisherTwoArgs{T1,T2}"/>) and subscription provider
	/// (<see cref="IAsyncSubscribableTwoArgs{T1,T2}"/>) in one object.
	/// </summary>
	/// <typeparam name="T1">First argument type.</typeparam>
	/// <typeparam name="T2">Second argument type.</typeparam>
	public interface IAsyncBroadcasterTwoArgs<T1, T2>
		: IAsyncPublisherTwoArgs<T1, T2>,
		  IAsyncSubscribableTwoArgs<T1, T2>,
		  ICleanuppable,
		  IDisposable
	{
	}
}
