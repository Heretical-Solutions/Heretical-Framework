using System;

namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Decides whether a log should proceed BEFORE any allocation happens.
	/// This is the mechanism for early return — checked at Prepare() time.
	/// </summary>
	public interface ILogFilter
	{
		/// <summary>
		/// Fast pre-check called during Prepare().
		/// If any filter returns false, Prepare() returns NullLogStatement
		/// and no LogEntry is allocated.
		/// </summary>
		/// <returns></returns>
		bool ShouldLog(
			Type sourceType,
			ESeverity severity);

		/// <summary>
		/// Optional post-check called after enrichment, before sink emission.
		/// Allows filters that need to inspect the fully populated LogEntry.
		/// Return true to allow, false to suppress.
		/// </summary>
		/// <returns></returns>
		bool ShouldEmit(
			ILogEntry entry);
	}
}
