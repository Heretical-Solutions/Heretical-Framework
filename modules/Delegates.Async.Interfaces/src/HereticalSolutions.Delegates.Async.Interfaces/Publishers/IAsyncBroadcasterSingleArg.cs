using System;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Full async single-argument publisher: event invoker
	/// (<see cref="IAsyncPublisherSingleArg{T1}"/>) and subscription provider
	/// (<see cref="IAsyncSubscribableSingleArg{T1}"/>) in one object.
	/// </summary>
	/// <typeparam name="T1">Argument type.</typeparam>
	public interface IAsyncBroadcasterSingleArg<T1>
		: IAsyncPublisherSingleArg<T1>,
		  IAsyncSubscribableSingleArg<T1>,
		  ICleanuppable,
		  IDisposable
	{
	}
}
