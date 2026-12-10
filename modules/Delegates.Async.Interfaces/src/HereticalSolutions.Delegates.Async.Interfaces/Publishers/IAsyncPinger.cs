using System;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Delegates.Async
{
	/// <summary>
	/// Full async parameterless publisher: event invoker
	/// (<see cref="IAsyncPublisherNoArgs"/>) and subscription provider
	/// (<see cref="IAsyncSubscribableNoArgs"/>) in one object.
	/// </summary>
	/// <remarks>
	/// Lifetime is managed by the class that uses the pinger. Instances are
	/// created via <c>IAsyncPublisherFactory</c>.
	/// </remarks>
	public interface IAsyncPinger
		: IAsyncPublisherNoArgs,
		  IAsyncSubscribableNoArgs,
		  ICleanuppable,
		  IDisposable
	{
	}
}
