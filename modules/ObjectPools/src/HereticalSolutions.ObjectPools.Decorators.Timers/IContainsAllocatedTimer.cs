using HereticalSolutions.Delegates;
using HereticalSolutions.Synchronization.Time.TimerManagers;
using HereticalSolutions.Synchronization.Time.Timers;

namespace HereticalSolutions.ObjectPools.Decorators.Timers
{
	/// <summary>
	/// Metadata marking a lease as having an allocated auto-return timer.
	/// </summary>
	public interface IContainsAllocatedTimer
	{
	/// <summary>The allocated timer handle, or null if none is active. Set by the timer decorator on pop/push.</summary>
	ITimerHandle TimerHandle { get; set; }

	/// <summary>The subscription that returns the lease to the pool on timeout. Set at lease creation.</summary>
	ISubscriptionSingleArg<ITimer> PushToPoolOnTimeoutSubscription { get; set; }
	}
}
