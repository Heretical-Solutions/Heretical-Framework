using System;

namespace HereticalSolutions.LifetimeManagement
{
	/// <summary>
	/// Synchronization flags for hierarchical lifetimes.
	/// <see cref="SYNC_WITH_PARENT"/> gates setup and initialize propagation
	/// only. Cleanup and teardown ALWAYS propagate from parent to child
	/// (documented behavior); a child that must not be torn down with its
	/// parent should call HierarchicalLifetime.Detach() beforehand.
	/// </summary>
	[Flags]
	public enum ESynchronizationFlags
	{
		NONE = 0,

		SYNC_WITH_PARENT = 1 << 0,
	}
}
