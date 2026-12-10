using System;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Delegates
{
	/// <summary>
	/// Full parameterless publisher: event invoker
	/// (<see cref="IPublisherNoArgs"/>) and subscription provider
	/// (<see cref="ISubscribableNoArgs"/>) in one object.
	/// </summary>
	/// <remarks>
	/// Lifetime is managed by the class that uses the pinger: call
	/// <see cref="ICleanuppable.Cleanup"/> or <see cref="IDisposable.Dispose"/>
	/// to detach all subscriptions and release internal pooled resources.
	/// Instances are created via <c>IPublisherFactory</c>.
	/// </remarks>
	public interface IPinger
		: IPublisherNoArgs,
		  ISubscribableNoArgs,
		  ICleanuppable,
		  IDisposable
	{
	}
}
