using System;

namespace HereticalSolutions.Synchronization.Time.Timers
{
	/// <summary>
	/// Provides the current wall-clock time in UTC. Injected into wall-clock timers
	/// so that time is deterministic in tests and timezone/DST-safe at runtime.
	/// </summary>
	public interface IDateTimeProvider
	{
		DateTime UtcNow { get; }
	}
}
