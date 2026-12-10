using HereticalSolutions.Delegates;
using HereticalSolutions.LifetimeManagement;
using HereticalSolutions.Synchronization.Time.TimerManagers;
using HereticalSolutions.Synchronization.Time.Timers;

namespace HereticalSolutions.ObjectPools.Decorators.Timers
{
	/// <summary>
	/// <see cref="IContainsAllocatedTimer"/> implementation. Holds the timer handle
	/// and the push-on-timeout subscription.
	/// </summary>
	public sealed class AllocatedTimerMetadata
		: IContainsAllocatedTimer,
		  ICleanuppable,
		  System.IDisposable
	{
		/// <inheritdoc/>
		public ITimerHandle TimerHandle { get; set; }

		/// <inheritdoc/>
		public ISubscriptionSingleArg<ITimer> PushToPoolOnTimeoutSubscription { get; set; }

		/// <inheritdoc/>
		public void Cleanup()
		{
			if (TimerHandle is ICleanuppable cleanuppableHandle)
				cleanuppableHandle.Cleanup();

			if (PushToPoolOnTimeoutSubscription is ICleanuppable cleanuppableSubscription)
				cleanuppableSubscription.Cleanup();
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			if (TimerHandle is System.IDisposable disposableHandle)
				disposableHandle.Dispose();

			if (PushToPoolOnTimeoutSubscription is System.IDisposable disposableSubscription)
				disposableSubscription.Dispose();
		}
	}
}
